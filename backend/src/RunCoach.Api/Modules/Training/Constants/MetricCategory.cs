namespace RunCoach.Api.Modules.Training.Constants;

/// <summary>
/// Controls how the formatter shows missing metrics. It marks missing
/// effort signals explicitly and omits other absent values.
/// </summary>
public enum MetricCategory
{
    /// <summary>
    /// Effort / intensity signals (heart rate, RPE). Their <em>absence</em> is
    /// itself coaching signal, so the formatter emits an explicit
    /// "(no HR/RPE)" marker when none are present.
    /// </summary>
    Effort = 0,

    /// <summary>
    /// Biomechanical detail (cadence, power, elevation gain, running dynamics).
    /// Rendered when present; silently omitted when absent (their absence is
    /// not coaching signal).
    /// </summary>
    Peripheral = 1,

    /// <summary>
    /// Surrounding context (calories, HRV, sleep / recovery scores, weather,
    /// terrain). Rendered when present; silently omitted when absent.
    /// </summary>
    Contextual = 2,
}
