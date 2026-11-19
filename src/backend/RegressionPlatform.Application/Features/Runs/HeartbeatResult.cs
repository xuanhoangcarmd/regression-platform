namespace RegressionPlatform.Application.Features.Runs;

/// <summary>Outcome of an executor heartbeat.</summary>
public enum HeartbeatResult
{
    /// <summary>Still Running under this instance.</summary>
    Alive,

    /// <summary>
    /// Another instance running older code had finalized the run (Failed / Completed) while this owner
    /// was alive; the run is Running under this instance again.
    /// </summary>
    Reclaimed,

    /// <summary>No longer this instance's run (stopped, re-run, or failed for a stale heartbeat).</summary>
    Lost,
}
