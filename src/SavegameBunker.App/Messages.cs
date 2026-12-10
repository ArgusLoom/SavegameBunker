using System.Globalization;
using SavegameBunker.App.Properties;
using SavegameBunker.Core.Outcomes;

namespace SavegameBunker.App;

/// <summary>
/// The one place an <see cref="OperationError"/> becomes text (CONT-04). Core returns a code and
/// arguments and never words a message, so wording lives in <c>Strings.resx</c> and a contract can
/// assert on the code.
/// </summary>
internal static class Messages
{
    /// <summary>
    /// Describes <paramref name="error"/> for the user from the resource <c>Error_&lt;Code&gt;</c>.
    /// </summary>
    /// <remarks>
    /// The arguments are passed to <see cref="string.Format(IFormatProvider, string, object[])"/> as
    /// values and the resource text is the only format string, so a file name that contains braces is
    /// shown literally and cannot throw or alter the formatting (T-02-16). <see cref="OperationError.Detail"/>
    /// is exception text for the log and is never appended (T-02-15).
    /// </remarks>
    /// <exception cref="InvalidOperationException">
    /// No resource exists for the code; <c>ResxCoverageTests</c> makes that unreachable in a built tree.
    /// </exception>
    internal static string Describe(OperationError error)
    {
        ArgumentNullException.ThrowIfNull(error);

        string key = "Error_" + error.Code;
        string template = Strings.ResourceManager.GetString(key, Strings.Culture)
            ?? throw new InvalidOperationException($"No resource string named {key} exists for error code {error.Code}.");

        return Format(template, error.Arguments);
    }

    /// <summary>Formats <paramref name="template"/> with <paramref name="arguments"/> as values, in list order.</summary>
    internal static string Format(string template, IReadOnlyList<string> arguments)
    {
        object[] values = [.. arguments];
        return string.Format(CultureInfo.CurrentCulture, template, values);
    }
}
