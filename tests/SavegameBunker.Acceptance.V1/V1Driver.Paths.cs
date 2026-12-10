using System.Text.RegularExpressions;
using SavegameBunker.Acceptance.Driver;
using SavegameBunker.Services;

namespace SavegameBunker.Acceptance.V1;

public sealed partial class V1Driver
{
    private const string PathResolverSource = "src/SavegameBunker/Services/PathResolver.cs";

    /// <summary>
    /// Every error text <c>PathResolver.TryResolve</c> produces at v1.0.2. v1 reports a failed
    /// resolution as prose only, so this table is how the driver learns which kind of failure it
    /// was; an unfamiliar text throws <see cref="UnmappedV1MessageException"/> instead of being
    /// guessed at. A pattern's <c>subject</c> group is the offending token a contract may assert.
    /// </summary>
    private static readonly MessageRule<PathFailureKind>[] PathRules =
    [
        new(PathFailureKind.Empty, Exact: "path is empty", Pattern: null,
            Source: PathResolverSource + "#L47@v1.0.2"),
        new(PathFailureKind.UnresolvedVariable, Exact: null,
            Pattern: "unresolved variable (?<subject>%[^%]+%) in \".*\"",
            Source: PathResolverSource + "#L93@v1.0.2"),
        new(PathFailureKind.NotAbsolute, Exact: null,
            Pattern: "\"(?<subject>.*)\" is not an absolute path",
            Source: PathResolverSource + "#L111@v1.0.2"),
        new(PathFailureKind.Unusable, Exact: null,
            Pattern: "\"(?<subject>.*)\" is not a usable path: .*",
            Source: PathResolverSource + "#L117@v1.0.2"),
    ];

    public PathResolution Resolve(string? pathTemplate, string? baseDir)
    {
        if (PathResolver.TryResolve(pathTemplate, baseDir, out var path, out var error))
        {
            return new PathResolution(true, path, null, null);
        }

        var kind = V1MessageMap.Map(PathRules, error);
        return new PathResolution(false, null, kind, PathFailureSubject(error!));
    }

    public string ToTemplate(string absolutePath) => PathResolver.ToTemplate(absolutePath);

    public bool IsSafeId(string id) => IdSlug.IsSafe(id);

    public string DeriveId(string displayName) => IdSlug.Derive(displayName);

    public bool IsSameOrInside(string candidate, string parent) => PathCompare.IsSameOrInside(candidate, parent);

    /// <summary>The <c>subject</c> group of the rule that matched <paramref name="error"/>, or null when that rule has none.</summary>
    private static string? PathFailureSubject(string error)
    {
        foreach (var rule in PathRules)
        {
            if (rule.Pattern is null)
            {
                continue;
            }

            var match = Regex.Match(
                error,
                @"\A(?:" + rule.Pattern + @")\z",
                RegexOptions.CultureInvariant | RegexOptions.Singleline);
            if (match.Success)
            {
                return match.Groups["subject"].Value;
            }
        }

        return null;
    }
}
