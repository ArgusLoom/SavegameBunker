using System.Text.RegularExpressions;
using SavegameBunker.Core.Outcomes;

namespace SavegameBunker.Core.Paths;

/// <summary>
/// Expands the path templates used in the catalog file and turns an absolute folder back into one.
/// </summary>
/// <remarks>
/// Handles the five documented variables: <c>%DOCUMENTS%</c>, <c>%SAVEDGAMES%</c>, <c>%APPDATA%</c>,
/// <c>%LOCALAPPDATA%</c> and <c>%USERPROFILE%</c>. All five come from the injected
/// <see cref="KnownFolderValues"/>, never from the machine (ARCH-07), so the result is a function
/// of the arguments. The two pseudo-variables exist because Windows lets Documents and Saved Games
/// be relocated away from the user profile, which makes a hardcoded
/// <c>%USERPROFILE%\Documents</c> wrong on a large share of machines.
///
/// Forward slashes are accepted so catalog files can be hand-edited without doubling every
/// backslash, the one genuine hand-editing hazard JSON has for Windows paths.
///
/// A template that cannot be fully resolved is reported rather than turned into a path relative to
/// the application directory: an unexpanded <c>%VAR%</c> would otherwise produce a plausible,
/// wrong location. Process environment variables (<c>%TEMP%</c>, <c>%PATH%</c>, ...) are not part
/// of the catalog's contract and are deliberately not expanded (BHV-PATHS-008).
///
/// Path syntax follows the host's <see cref="Path"/> rules, as v1 did: Linux is therefore no oracle
/// for Windows path forms such as drive letters or UNC shares.
/// </remarks>
public sealed class PathResolver
{
    // Matches a %...% pair, the only shape a variable token can take. A lone "%" that is not
    // paired with a closing one (a literal percent sign in a folder name, e.g. "C:\100% saves")
    // never matches this and so is never mistaken for an unresolved variable.
    private static readonly Regex VariableToken = new("%[^%]+%", RegexOptions.Compiled);

    private readonly KnownFolderValues _folders;

    /// <summary>Creates a resolver over the given known folders.</summary>
    public PathResolver(KnownFolderValues folders)
    {
        ArgumentNullException.ThrowIfNull(folders);
        _folders = folders;
    }

    /// <summary>
    /// Expands <paramref name="template"/> to an absolute path.
    /// </summary>
    /// <param name="template">The raw template from the catalog file.</param>
    /// <param name="baseDirectory">
    /// Directory a relative template is resolved against: the catalog file's own folder, for
    /// <c>backupRoot</c>. Null means the template must expand to an absolute path.
    /// </param>
    /// <returns>The resolved absolute path, or the reason resolution failed.</returns>
    public Result<string> Resolve(string? template, string? baseDirectory)
    {
        if (string.IsNullOrWhiteSpace(template))
        {
            return Result.Fail<string>(OperationError.Of(ErrorCode.PathEmpty));
        }

        // A pseudo-variable is substituted only when its folder is known. A null or empty value
        // leaves the token in place, so the leftover-% guard below reports "unresolved variable
        // %SAVEDGAMES%" instead of the misleading "not an absolute path" a rootless substitution
        // would produce.
        var withDocuments = Substitute(template, "%DOCUMENTS%", _folders.Documents);
        var withSavedGames = Substitute(withDocuments, "%SAVEDGAMES%", _folders.SavedGames);

        // Only the five documented variables are expanded, deliberately not the process
        // environment, which would silently expand %TEMP% or %PATH% when they appear in a template.
        var expanded = VariableToken.Replace(withSavedGames, match => match.Value.ToUpperInvariant() switch
        {
            "%APPDATA%" => _folders.AppData,
            "%LOCALAPPDATA%" => _folders.LocalAppData,
            "%USERPROFILE%" => _folders.UserProfile,
            _ => match.Value,
        });

        // A %...% pair that survived substitution is an unresolved variable: left alone it would
        // become a relative path segment and resolve against the application directory.
        var unresolved = VariableToken.Match(expanded);
        if (unresolved.Success)
        {
            return Result.Fail<string>(OperationError.Of(ErrorCode.PathUnresolvedVariable, unresolved.Value));
        }

        expanded = expanded.Replace('/', Path.DirectorySeparatorChar);

        try
        {
            if (Path.IsPathRooted(expanded))
            {
                return Result.Ok(Path.GetFullPath(expanded));
            }

            if (baseDirectory is not null)
            {
                return Result.Ok(Path.GetFullPath(Path.Combine(baseDirectory, expanded)));
            }

            return Result.Fail<string>(OperationError.Of(ErrorCode.PathNotAbsolute, template));
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException or IOException)
        {
            return Result.Fail<string>(OperationError.Of(ErrorCode.PathUnusable, template).WithDetail(ex.Message));
        }
    }

    /// <summary>
    /// Converts an absolute folder into the longest-matching <c>%VAR%</c> template, the reverse of
    /// <see cref="Resolve"/>. Used when the user picks a folder in a dialog: storing a template
    /// instead of a machine-specific path keeps the catalog usable after Documents or AppData
    /// relocate (OneDrive Known Folder Move, a new machine, a new user account).
    /// </summary>
    /// <remarks>
    /// Selection is "longest resolved root wins" with no hand-ordered priority list on top, so
    /// the result does not depend on the field order of <see cref="KnownFolderValues"/> and
    /// <c>%SAVEDGAMES%</c> beats <c>%USERPROFILE%</c> when Saved Games sits inside the profile. A
    /// folder that merely shares a name prefix with a root (<c>Users/Player2</c> against
    /// <c>Users/Player</c>) is not inside it. A folder under no root is returned as a plain
    /// absolute path with forward slashes. A drive root (<c>E:\</c>) stays a root (<c>E:/</c>)
    /// rather than being trimmed to <c>E:</c>, which Windows reads as the current directory on that
    /// drive.
    /// </remarks>
    public string ToTemplate(string absolutePath)
    {
        var candidates = new (string Token, string? Value)[]
        {
            ("%SAVEDGAMES%", _folders.SavedGames),
            ("%DOCUMENTS%", _folders.Documents),
            ("%APPDATA%", _folders.AppData),
            ("%LOCALAPPDATA%", _folders.LocalAppData),
            ("%USERPROFILE%", _folders.UserProfile),
        };

        var target = Normalize(absolutePath);

        var best = candidates
            .Where(c => !string.IsNullOrEmpty(c.Value))
            .Select(c => (c.Token, Value: Normalize(c.Value!)))
            .Where(c => IsSameOrInside(target, c.Value))
            .OrderByDescending(c => c.Value.Length)
            .FirstOrDefault();

        if (best.Token is null)
        {
            return target.Replace(Path.DirectorySeparatorChar, '/');
        }

        var remainderStart = Path.EndsInDirectorySeparator(best.Value)
            ? best.Value.Length
            : best.Value.Length + 1;
        var remainder = target.Length == best.Value.Length
            ? ""
            : target[remainderStart..];

        return remainder.Length == 0
            ? best.Token
            : $"{best.Token}/{remainder.Replace(Path.DirectorySeparatorChar, '/')}";
    }

    private static string Substitute(string template, string token, string? folder) =>
        template.Contains(token, StringComparison.OrdinalIgnoreCase) && !string.IsNullOrEmpty(folder)
            ? template.Replace(token, folder, StringComparison.OrdinalIgnoreCase)
            : template;

    // Full path with any trailing separator trimmed, except a drive root, which keeps its
    // separator: trimming "E:\" to "E:" would name the current directory on that drive. Plan
    // 02-07 replaces these two helpers with the shared Windows path comparer.
    private static string Normalize(string path)
    {
        var full = Path.GetFullPath(path);
        return Path.EndsInDirectorySeparator(full) && full.Length == Path.GetPathRoot(full)?.Length
            ? full
            : Path.TrimEndingDirectorySeparator(full);
    }

    private static bool IsSameOrInside(string candidate, string parent)
    {
        var prefix = Path.EndsInDirectorySeparator(parent) ? parent : parent + Path.DirectorySeparatorChar;
        return candidate.Equals(parent, StringComparison.OrdinalIgnoreCase)
            || candidate.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
    }
}
