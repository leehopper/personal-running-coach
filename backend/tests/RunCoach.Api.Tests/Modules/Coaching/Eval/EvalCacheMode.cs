namespace RunCoach.Api.Tests.Modules.Coaching.Eval;

/// <summary>
/// Controls how eval tests interact with the LLM API response cache.
/// Set via the EVAL_CACHE_MODE environment variable.
/// </summary>
public enum EvalCacheMode
{
    /// <summary>
    /// Default, cache-only mode, whether or not an API key is configured. No API calls
    /// are made. Cache misses throw a descriptive exception indicating which client
    /// needs re-recording.
    /// </summary>
    Replay,

    /// <summary>
    /// Live, billed API calls with response caching enabled. Must be requested
    /// explicitly and requires a valid Anthropic API key.
    /// </summary>
    Record,
}
