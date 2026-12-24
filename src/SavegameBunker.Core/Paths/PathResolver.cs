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
    // never matches this and so is never mistaken for an unresolved variable. A variable name holds
    // no path separator, so percent signs in two different segments ("100%/50%") are literal too.
    private static readonly Regex VariableToken = new(@"%[^%/\\]+%", RegexOptions.Compiled);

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

        // One pass over the template's own tokens: only the five documented variables are expanded,
        // deliberately not the process environment, which would silently expand %TEMP% or %PATH%.
        // Any other token is an unresolved variable; left alone it would become a relative path
        // segment and resolve against the application directory. Deciding this on the template
        // rather than on the expanded text keeps a known folder whose own name holds percent signs
        // ("D:\50% off\100% saves") from being read as a variable (BHV-PATHS-009). A pseudo-variable
        // whose folder is unknown (null or empty) is reported as unresolved too, not substituted
        // into a rootless path that would only fail later as "not absolute".
        string? unresolved = null;
        var expanded = VariableToken.Replace(template, match =>
        {
            string? value = match.Value.ToUpperInvariant() switch
            {
                "%DOCUMENTS%" => _folders.Documents,
                "%SAVEDGAMES%" => _folders.SavedGames,
                "%APPDATA%" => _folders.AppData,
                "%LOCALAPPDATA%" => _folders.LocalAppData,
                "%USERPROFILE%" => _folders.UserProfile,
                _ => null,
            };

            if (string.IsNullOrEmpty(value))
            {
                unresolved ??= match.Value;
                return match.Value;
            }

            return value;
        });

        if (unresolved is not null)
        {
            return Result.Fail<string>(OperationError.Of(ErrorCode.PathUnresolvedVariable, unresolved));
        }

        expanded = expanded.Replace('/', Path.DirectorySeparatorChar);

        // Windows reads "C:" and "C:saves" from the current directory of that drive, which is wherever the process happens to
        // stand. A bare drive means its top; a name right behind the colon means nothing that could be relied on.
        if (OperatingSystem.IsWindows() && expanded.Length >= 2 && expanded[1] == ':' && char.IsAsciiLetter(expanded[0]))
        {
            if (expanded.Length == 2)
            {
                expanded += Path.DirectorySeparatorChar;
            }
            else if (expanded[2] != Path.DirectorySeparatorChar)
            {
                return Result.Fail<string>(OperationError.Of(ErrorCode.PathNotAbsolute, template));
            }
        }

        try
        {
            // "\saves" with no base would take the drive of the current directory.
            if (Path.IsPathRooted(expanded) && (baseDirectory is not null || Path.IsPathFullyQualified(expanded)))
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

    // Full path with any trailing separator trimmed, except a drive root, which keeps its
    // separator: trimming "E:\" to "E:" would name the current directory on that drive. These two
    // helpers deliberately stay separate from WindowsPathComparer: they build a path string and keep
    // its spelling exactly, because NTFS keeps NFC and NFD spellings as two folders and a template
    // that respelled a name would resolve to the other folder and break the round trip (BHV-PATHS-021).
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
