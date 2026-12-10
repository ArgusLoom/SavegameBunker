namespace SavegameBunker.Core.Outcomes;

/// <summary>
/// The closed set of reasons an operation can fail with. The UI maps each code to a message and
/// formats it with <see cref="OperationError.Arguments"/>; Core never produces user-facing text,
/// so a wording change cannot alter behaviour and a contract can assert on the code instead of
/// parsing prose (the v1 driver had to map messages back to kinds).
/// </summary>
/// <remarks>
/// Every member needs an <see cref="ErrorParametersAttribute"/> and an <c>Error_&lt;Member&gt;</c>
/// string in App's <c>Strings.resx</c> (CONT-04); <c>ResxCoverageTests</c> fails on a member without
/// either and on a text whose format items do not match the declared parameters.
/// </remarks>
public enum ErrorCode
{
    /// <summary>The path template was null, empty or whitespace.</summary>
    [ErrorParameters]
    PathEmpty,

    /// <summary>
    /// A <c>%NAME%</c> token could not be resolved. The first argument is the token. Process
    /// environment variables are deliberately never expanded, so any unknown token lands here.
    /// </summary>
    [ErrorParameters("variable")]
    PathUnresolvedVariable,

    /// <summary>The template expanded to a relative path and no base directory was given. The first argument is the template.</summary>
    [ErrorParameters("template")]
    PathNotAbsolute,

    /// <summary>The host rejected the expanded path. The first argument is the template; the exception text is in <see cref="OperationError.Detail"/>.</summary>
    [ErrorParameters("template")]
    PathUnusable,
}
