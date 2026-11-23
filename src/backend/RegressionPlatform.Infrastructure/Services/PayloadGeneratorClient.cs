using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using RegressionPlatform.Application.Features.PayloadGenerator;
using RegressionPlatform.Shared.Results;

namespace RegressionPlatform.Infrastructure.Services;

/// <summary>Settings for the external Payload V6 Generator service (section <c>PayloadGenerator</c>).</summary>
public sealed class PayloadGeneratorOptions
{
    public const string SectionName = "PayloadGenerator";

    /// <summary>Used when the setting is missing: the dev service the web UI also defaults to (not a secret).</summary>
    public const string DefaultBaseUrl = "https://dev-core-service.innova.com/payload-v6-generator/api";

    /// <summary>Base URL of the generator API, e.g. https://dev-core-service.innova.com/payload-v6-generator/api.</summary>
    public string BaseUrl { get; set; } = string.Empty;

    public int TimeoutSeconds { get; set; } = 60;
}

/// <summary>Typed HttpClient for the Payload V6 Generator (same endpoint the web UI's Payload Generator calls).</summary>
public sealed class PayloadGeneratorClient(HttpClient httpClient, ILogger<PayloadGeneratorClient> logger) : IPayloadGeneratorClient
{
    private const int MaxErrorChars = 500;

    public async Task<Result<GeneratedPayload>> GenerateRawPayloadAsync(JsonElement request, CancellationToken cancellationToken)
    {
        if (httpClient.BaseAddress is null)
        {
            return Result<GeneratedPayload>.Failure(
                new Error("PayloadGenerator.NotConfigured", "PayloadGenerator:BaseUrl is not configured.")
            );
        }

        try
        {
            using var response = await httpClient.PostAsJsonAsync("generate-raw-payload", request, cancellationToken);
            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("Payload generator returned {StatusCode}", (int)response.StatusCode);
                return Result<GeneratedPayload>.Failure(
                    new Error("PayloadGenerator.Failed", $"Payload generator returned {(int)response.StatusCode}: {Cut(body)}")
                );
            }

            using var document = JsonDocument.Parse(body);
            var payload = document.RootElement.ValueKind == JsonValueKind.Object
                && document.RootElement.TryGetProperty("payload", out var value)
                && value.ValueKind == JsonValueKind.String
                    ? value.GetString()
                    : null;
            if (payload is null)
            {
                return Result<GeneratedPayload>.Failure(
                    new Error("PayloadGenerator.InvalidResponse", $"Unexpected generator response: {Cut(body)}")
                );
            }

            JsonElement? warnings = document.RootElement.TryGetProperty("warnings", out var warningsElement)
                ? warningsElement.Clone()
                : null;
            return Result<GeneratedPayload>.Success(new GeneratedPayload(payload, warnings));
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            logger.LogWarning(ex, "Payload generator call failed");
            return Result<GeneratedPayload>.Failure(new Error("PayloadGenerator.Unavailable", $"Payload generator call failed: {ex.Message}"));
        }
    }

    public async Task<Result<JsonElement>> GetReferenceAsync(string path, CancellationToken cancellationToken)
    {
        if (httpClient.BaseAddress is null)
        {
            return Result<JsonElement>.Failure(new Error("PayloadGenerator.NotConfigured", "PayloadGenerator:BaseUrl is not configured."));
        }

        try
        {
            using var response = await httpClient.GetAsync(path, cancellationToken);
            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return Result<JsonElement>.Failure(
                    new Error("PayloadGenerator.Failed", $"Payload generator returned {(int)response.StatusCode} for {path}: {Cut(body)}")
                );
            }

            using var document = JsonDocument.Parse(body);
            return Result<JsonElement>.Success(document.RootElement.Clone());
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            logger.LogWarning(ex, "Payload generator reference call {Path} failed", path);
            return Result<JsonElement>.Failure(new Error("PayloadGenerator.Unavailable", $"Payload generator call failed: {ex.Message}"));
        }
    }

    private static string Cut(string text) => text.Length <= MaxErrorChars ? text : text[..MaxErrorChars] + "…";
}
