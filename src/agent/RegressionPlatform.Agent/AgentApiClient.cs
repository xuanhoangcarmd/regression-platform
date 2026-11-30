using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace RegressionPlatform.Agent;

// ---- Contracts of the platform's /api/agent (camelCase JSON) ----

public sealed record AgentInfo(string AgentName, string MinVersion, DateTime ServerTimeUtc);

/// <summary>A run the agent can take: Pending / Queued (run it) or Failed / Cancelled (continue it).</summary>
public sealed record AvailableRun(
    long RunId,
    string ProjectCode,
    string Title,
    string? Sprint,
    string Environment,
    string Status,
    string? Language,
    string? DatasetName,
    DateTime CreatedDate,
    int StoredResponses
)
{
    public bool IsContinue => Status is "Failed" or "Cancelled";
}

public sealed record ClaimResult(string Lease, long RunId, string Title, string? Sprint, string Environment, int HeartbeatSeconds);

public sealed record PlanHeader(string Key, string Value);

public sealed record PlannedRequest(long RequestId, int ApiId, string Method, string Url, IReadOnlyList<PlanHeader> Headers, string? Body);

public sealed record RunPlan(
    long RunId,
    string Environment,
    int MaxParallelApis,
    int MaxParallelRequestsPerApi,
    int TotalRequests,
    int AlreadyStored,
    IReadOnlyList<PlannedRequest> Requests
);

public sealed record ResponseItem(
    long RequestId,
    int? StatusCode,
    int DurationMs,
    string? Body,
    IReadOnlyDictionary<string, string>? Headers,
    string? Error
);

public sealed record SubmitResult(int Stored, int Duplicates, bool Owned);

public sealed record HeartbeatResult(bool Owned, string? Status);

/// <summary>An error the platform returned (ProblemDetails detail, or a short status text).</summary>
public sealed class AgentApiException(HttpStatusCode status, string message) : Exception(message)
{
    public HttpStatusCode Status { get; } = status;
}

/// <summary>Thin client for the platform's Execution Agent API. Adds token, version and (per run) lease headers.</summary>
public sealed class AgentApiClient : IDisposable
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private readonly HttpClient http;

    public AgentApiClient(string serverUrl, string token)
    {
        http = new HttpClient
        {
            BaseAddress = new Uri(serverUrl.TrimEnd('/') + "/api/agent/"),
            Timeout = TimeSpan.FromMinutes(5), // large plans / batches
        };
        http.DefaultRequestHeaders.Add("X-Agent-Token", token);
        http.DefaultRequestHeaders.Add("X-Agent-Version", AppInfo.Version);
    }

    public Task<AgentInfo> GetInfoAsync(CancellationToken ct) => SendAsync<AgentInfo>(HttpMethod.Get, "info", null, null, ct);

    public Task<List<AvailableRun>> GetAvailableRunsAsync(CancellationToken ct) =>
        SendAsync<List<AvailableRun>>(HttpMethod.Get, "runs/available", null, null, ct);

    public Task<ClaimResult> ClaimAsync(long runId, string machineName, CancellationToken ct) =>
        SendAsync<ClaimResult>(HttpMethod.Post, $"runs/{runId}/claim", null, new { machineName }, ct);

    public Task<RunPlan> GetPlanAsync(long runId, string lease, CancellationToken ct) =>
        SendAsync<RunPlan>(HttpMethod.Get, $"runs/{runId}/plan", lease, null, ct);

    public Task<SubmitResult> SubmitAsync(long runId, string lease, IReadOnlyList<ResponseItem> items, CancellationToken ct) =>
        SendAsync<SubmitResult>(HttpMethod.Post, $"runs/{runId}/responses", lease, new { items }, ct);

    public Task<HeartbeatResult> HeartbeatAsync(long runId, string lease, CancellationToken ct) =>
        SendAsync<HeartbeatResult>(HttpMethod.Post, $"runs/{runId}/heartbeat", lease, null, ct);

    public Task CompleteAsync(long runId, string lease, CancellationToken ct) =>
        SendAsync<object>(HttpMethod.Post, $"runs/{runId}/complete", lease, null, ct);

    public Task StopAsync(long runId, string lease, CancellationToken ct) =>
        SendAsync<object>(HttpMethod.Post, $"runs/{runId}/stop", lease, null, ct);

    private async Task<T> SendAsync<T>(HttpMethod method, string path, string? lease, object? body, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(method, path);
        if (lease is not null)
        {
            request.Headers.Add("X-Agent-Lease", lease);
        }
        if (body is not null)
        {
            // Buffered (Content-Length set) rather than chunked: friendlier to proxies / IIS in front of the API.
            request.Content = new StringContent(JsonSerializer.Serialize(body, Json), System.Text.Encoding.UTF8, "application/json");
        }

        HttpResponseMessage response;
        try
        {
            response = await http.SendAsync(request, ct);
        }
        catch (HttpRequestException)
        {
            // Network-level failure: report it without the server address (it may be baked in and hidden).
            throw new AgentApiException(0, "Cannot reach the server — check the network / VPN.");
        }
        catch (TaskCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new AgentApiException(0, "The server did not respond in time.");
        }

        using var _ = response;
        if (!response.IsSuccessStatusCode)
        {
            throw new AgentApiException(response.StatusCode, await ReadErrorAsync(response, ct));
        }
        if (response.StatusCode == HttpStatusCode.NoContent || typeof(T) == typeof(object))
        {
            return default!;
        }
        return (await response.Content.ReadFromJsonAsync<T>(Json, ct))!;
    }

    private static async Task<string> ReadErrorAsync(HttpResponseMessage response, CancellationToken ct)
    {
        var text = await response.Content.ReadAsStringAsync(ct);
        try
        {
            using var document = JsonDocument.Parse(text);
            var root = document.RootElement;
            if (root.TryGetProperty("detail", out var detail) && detail.ValueKind == JsonValueKind.String)
            {
                return detail.GetString()!;
            }
            if (root.TryGetProperty("errors", out var errors) && errors.ValueKind == JsonValueKind.Object)
            {
                return string.Join("; ", errors.EnumerateObject().SelectMany(e => e.Value.EnumerateArray().Select(v => v.GetString())));
            }
            if (root.TryGetProperty("title", out var title) && title.ValueKind == JsonValueKind.String)
            {
                return title.GetString()!;
            }
        }
        catch (JsonException)
        {
            // not JSON
        }
        return $"{(int)response.StatusCode} {response.ReasonPhrase}";
    }

    public void Dispose() => http.Dispose();
}

internal static class AppInfo
{
    /// <summary>Agent version sent to the server ("1.0.0"); from the project's &lt;Version&gt;.</summary>
    public static readonly string Version = (typeof(AppInfo).Assembly.GetName().Version ?? new Version(1, 0, 0)).ToString(3);

    /// <summary>
    /// Server URL baked in at publish time (<c>-p:AgentServerUrl=…</c>); null in dev builds. When set, the
    /// window hides the Server URL field and never shows the address.
    /// </summary>
    public static readonly string? ServerUrl = typeof(AppInfo).Assembly
        .GetCustomAttributes(typeof(System.Reflection.AssemblyMetadataAttribute), false)
        .Cast<System.Reflection.AssemblyMetadataAttribute>()
        .FirstOrDefault(attribute => attribute.Key == "AgentServerUrl" && !string.IsNullOrWhiteSpace(attribute.Value))
        ?.Value?.Trim();
}
