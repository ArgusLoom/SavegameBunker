using System.Text.RegularExpressions;
using SavegameBunker.Acceptance.Driver;
using SavegameBunker.Models;
using SavegameBunker.Services;

namespace SavegameBunker.Acceptance.V1;

// Catalog slice: loading, seeding, validation problems, the guarded save and backup-root resolution.
public sealed partial class V1Driver
{
    private const string CatalogSource = "src/SavegameBunker/Services/GameCatalog.cs";

    /// <summary>
    /// Every message <c>GameCatalog</c> produces at v1.0.2 that the driver must classify. v1 reports
    /// a dropped entry, a fatal load and a refused save as prose only (the seeded flag, the fatal
    /// presence and the success flag are structured and are read directly), so these tables are how
    /// the driver learns the kind; an unfamiliar text throws <see cref="UnmappedV1MessageException"/>
    /// instead of being guessed at. A pattern's <c>subject</c> group is the label a contract may assert.
    /// </summary>
    private static class CatalogRules
    {
        /// <summary>The path-error texts a <c>backupRoot</c> problem can carry, taken from <c>PathRules</c> so they are never copied.</summary>
        private static string PathErrorAlternatives => string.Join(
            "|",
            PathRules.Select(rule => rule.Exact is not null
                ? Regex.Escape(rule.Exact)
                : "(?:" + rule.Pattern!.Replace("(?<subject>", "(?:", StringComparison.Ordinal) + ")"));

        /// <summary>Per-entry complaints in <c>CatalogLoad.Problems</c>.</summary>
        public static readonly MessageRule<CatalogProblemKind>[] Problems =
        [
            new(CatalogProblemKind.NullEntry, Exact: null,
                Pattern: @"(?<subject>entry \d+): is null, not a game object\.",
                Source: CatalogSource + "#L276@v1.0.2"),
            new(CatalogProblemKind.MissingId, Exact: null,
                Pattern: @"(?<subject>.+): ""id"" is missing\.",
                Source: CatalogSource + "#L286@v1.0.2"),
            new(CatalogProblemKind.UnsafeId, Exact: null,
                Pattern: @"(?<subject>.+): id ""(?<id>.*)"" may only contain a-z, 0-9 and '-'\.",
                Source: CatalogSource + "#L292@v1.0.2"),
            new(CatalogProblemKind.MissingDisplayName, Exact: null,
                Pattern: @"(?<subject>.+): ""displayName"" is missing\.",
                Source: CatalogSource + "#L298@v1.0.2"),
            new(CatalogProblemKind.MissingSaveDir, Exact: null,
                Pattern: @"(?<subject>.+): ""saveDirTemplate"" is missing\.",
                Source: CatalogSource + "#L304@v1.0.2"),
            new(CatalogProblemKind.DuplicateId, Exact: null,
                Pattern: @"(?<subject>.+): duplicate id ""(?<id>.*)""\.",
                Source: CatalogSource + "#L310@v1.0.2"),
            new(CatalogProblemKind.UnresolvablePath, Exact: null,
                Pattern: "(?<subject>backupRoot): (?:" + PathErrorAlternatives + ")",
                Source: CatalogSource + "#L268@v1.0.2"),
        ];

        /// <summary>
        /// <c>CatalogLoad.FatalError</c>: a text that says the content could not be parsed is
        /// <see cref="CatalogFatalKind.Malformed"/>; one that says the file could not be read or
        /// created is <see cref="CatalogFatalKind.Unreadable"/>.
        /// </summary>
        public static readonly MessageRule<CatalogFatalKind>[] Fatal =
        [
            new(CatalogFatalKind.Unreadable, Exact: null,
                Pattern: "No catalog at .+, and it could not be created: .*",
                Source: CatalogSource + "#L92@v1.0.2"),
            new(CatalogFatalKind.Unreadable, Exact: null,
                Pattern: ".+ could not be read: .*",
                Source: CatalogSource + "#L112@v1.0.2"),
            new(CatalogFatalKind.Malformed, Exact: null,
                Pattern: ".+ is not valid JSON: .*",
                Source: CatalogSource + "#L122@v1.0.2"),
            new(CatalogFatalKind.Malformed, Exact: null,
                Pattern: @".+ is empty\.",
                Source: CatalogSource + "#L126@v1.0.2"),
            new(CatalogFatalKind.Malformed, Exact: null,
                Pattern: @".+: ""games"" must be a list, not null\.",
                Source: CatalogSource + "#L129@v1.0.2"),
        ];

        /// <summary>The failed <c>OperationResult</c> of <c>GameCatalog.SaveAsync</c>.</summary>
        public static readonly MessageRule<CatalogSaveFailure>[] Save =
        [
            // str_save_changedOnDisk, Themes/Strings.en.xaml#L145@v1.0.2; the dash is U+2014.
            new(CatalogSaveFailure.ChangedOnDisk,
                Exact: "The games list changed on disk since it was loaded — possibly by another running copy of SavegameBunker. Nothing was saved. Refresh and try again.",
                Pattern: null,
                Source: CatalogSource + "#L198@v1.0.2"),
            new(CatalogSaveFailure.WriteFailed, Exact: null,
                Pattern: "Could not save .+: .*",
                Source: CatalogSource + "#L175@v1.0.2 and #L232@v1.0.2"),
        ];
    }

    public string DefaultCatalogPath => GameCatalog.DefaultPath;

    public async Task<CatalogLoadResult> LoadAsync(string catalogPath)
    {
        var load = await GameCatalog.LoadAsync(catalogPath);

        if (load.FatalError is { } fatal)
        {
            return new CatalogLoadResult(
                load.Path,
                Seeded: false,
                V1MessageMap.Map(CatalogRules.Fatal, fatal),
                new CatalogData(null, []),
                [],
                Stamp: null,
                FatalMessage: fatal);
        }

        var games = load.Catalog.Games
            .Select(g => new GameData(g.Id, g.DisplayName, g.SaveDirTemplate))
            .ToList();
        var problems = load.Problems
            .Select(p => new CatalogProblem(V1MessageMap.Map(CatalogRules.Problems, p), RuleSubject(CatalogRules.Problems, p)))
            .ToList();
        LoadStamp? stamp = load.LastWriteTimeUtc is { } writeTime ? new LoadStamp(writeTime) : null;

        return new CatalogLoadResult(
            load.Path,
            load.Seeded,
            Fatal: null,
            new CatalogData(load.Catalog.BackupRoot, games),
            problems,
            stamp);
    }

    public async Task<CatalogSaveOutcome> SaveAsync(string catalogPath, CatalogData data, LoadStamp? stamp)
    {
        var games = data.Games
            .Select(g => new Game { Id = g.Id, DisplayName = g.DisplayName, SaveDirTemplate = g.SaveDirTemplate })
            .ToList();
        var handedIn = games.Select(g => g.Id).ToList();
        DateTime? expected = stamp is null
            ? null
            : stamp.Token is DateTime writeTime
                ? writeTime
                : throw new InvalidOperationException("A LoadStamp from another engine was passed to V1Driver.SaveAsync.");

        var result = await GameCatalog.SaveAsync(
            catalogPath,
            new Catalog { BackupRoot = data.BackupRootTemplate, Games = games },
            expected);

        // v1 orders a projection at the write boundary and never the caller's own list
        // (GameCatalog.cs#L201-L205@v1.0.2). The driver checks it, so a contract that asserts the
        // caller's order survived a save is not vacuous just because the driver made a copy.
        if (!games.Select(g => g.Id).SequenceEqual(handedIn))
        {
            throw new InvalidOperationException("v1 reordered the games list that was handed to SaveAsync.");
        }

        return result.Success
            ? new CatalogSaveOutcome(OutcomeKind.Created, null, result.Message)
            : new CatalogSaveOutcome(OutcomeKind.Failed, V1MessageMap.Map(CatalogRules.Save, result.Message), result.Message);
    }

    public string ResolveCatalogPath(IReadOnlyList<string> args) => GameCatalog.ResolvePath(args);

    public BackupRootResolution ResolveBackupRoot(CatalogLoadResult load)
    {
        // TryResolveBackupRoot reads the backup root and the catalog's own path only.
        var v1Load = new CatalogLoad(
            load.Path,
            new Catalog { BackupRoot = load.Data.BackupRootTemplate },
            [],
            load.Seeded,
            FatalError: null);

        return GameCatalog.TryResolveBackupRoot(v1Load, out var root, out var error)
            ? new BackupRootResolution(true, root, null)
            : new BackupRootResolution(false, null, V1MessageMap.Map(PathRules, error));
    }

    /// <summary>The <c>subject</c> group of the rule that matches <paramref name="message"/>, or null when that rule has none.</summary>
    private static string? RuleSubject<TCode>(IReadOnlyList<MessageRule<TCode>> rules, string message)
    {
        foreach (var rule in rules)
        {
            if (rule.Pattern is null)
            {
                continue;
            }

            var match = Regex.Match(
                message,
                @"\A(?:" + rule.Pattern + @")\z",
                RegexOptions.CultureInvariant | RegexOptions.Singleline);
            if (match.Success)
            {
                return match.Groups["subject"].Success ? match.Groups["subject"].Value : null;
            }
        }

        return null;
    }
}
