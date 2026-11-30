namespace RegressionPlatform.API.Contracts;

/// <summary>
/// A header in a save request. For secret headers, set <c>ValueProvided=false</c> to keep the
/// stored value unchanged (then <c>Value</c> is ignored), or <c>true</c> with a new <c>Value</c> to change it.
/// <c>IsLanguage</c> marks the header carrying the API language (at most one per environment).
/// </summary>
public sealed record SaveConfigurationHeaderRequest(string Key, string? Value, bool IsSecret, bool ValueProvided, bool IsLanguage = false);

/// <summary>
/// Request body for saving one environment's configuration (environment + code come from the route).
/// <c>ExecutionMode</c>: 'Server' (default) or 'Agent' (runs wait for an Execution Agent).
/// </summary>
public sealed record SaveEnvironmentConfigurationRequest(
    string? BaseUrl,
    IReadOnlyList<SaveConfigurationHeaderRequest>? Headers,
    string? ExecutionMode = null
);
