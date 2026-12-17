namespace SavegameBunker.Core.Logging;

/// <summary>
/// How much the file log writes (APP-10). A level lets through itself and every level above it, so the
/// order of the members is the order of importance: <see cref="Error"/> is the quietest setting.
/// </summary>
/// <remarks>
/// The value is written to <c>settings.json</c> as the lower-case member name (<c>logLevel</c>, PA-08).
/// </remarks>
public enum LogLevel
{
    /// <summary>Something failed that the user may notice.</summary>
    Error,

    /// <summary>Something unexpected happened and the app carried on, such as a setting that fell back to its default.</summary>
    Warning,

    /// <summary>The ordinary course of the app; the default.</summary>
    Info,

    /// <summary>Detail for finding a fault.</summary>
    Debug,
}
