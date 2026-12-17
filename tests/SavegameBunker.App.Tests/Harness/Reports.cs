using SavegameBunker.Core.Backup;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.Layout;
using SavegameBunker.Core.Outcomes;

namespace SavegameBunker.App.Tests.Harness;

/// <summary>Hand-made status reports and layout verdicts, so a view-model test names the state it needs and nothing else.</summary>
internal static class Reports
{
    /// <summary>A report with the given verdict. <paramref name="newest"/> is the newest archive's time; null means no archive.</summary>
    public static StatusReport Of(
        StatusVerdictKind verdict,
        SaveFolderState save = SaveFolderState.Found,
        DateTime? newest = null,
        long bytes = 1024,
        long files = 3,
        int? skipped = null,
        string game = "any")
    {
        StoredArchive? archive = newest is { } at ? Archive(game, at) : null;
        var summary = new SaveSummary(
            save,
            save == SaveFolderState.Found ? files : 0,
            save == SaveFolderState.Found ? bytes : 0,
            save == SaveFolderState.Found ? OrDefault(newest) : null,
            false,
            [],
            []);
        return new StatusReport(summary, new StatusVerdict(verdict, newest, null, SkippedCount: skipped), archive);

        static DateTime OrDefault(DateTime? value) => value ?? new DateTime(2026, 12, 1, 12, 0, 0, DateTimeKind.Unspecified);
    }

    /// <summary>An archive of <paramref name="game"/> taken at <paramref name="takenAt"/> (local wall clock).</summary>
    public static StoredArchive Archive(string game, DateTime takenAt, long size = 2048, ArchiveKind kind = ArchiveKind.Complete)
    {
        string fileName = takenAt.ToString("yyyy-MM-dd_HH-mm-ss", System.Globalization.CultureInfo.InvariantCulture) + ".zip";
        return new StoredArchive(
            GameId.Create(game)!,
            fileName,
            "C:/fake/backups/" + game + "/" + fileName,
            null,
            takenAt,
            new DateTimeOffset(takenAt, TimeSpan.Zero),
            kind,
            false,
            size);
    }

    /// <summary>A verdict of the layout check that finds no overlap.</summary>
    public static LayoutVerdict Disjoint() => new LayoutDisjoint();

    /// <summary>A layout verdict that says the save folder contains the backup folder.</summary>
    public static LayoutVerdict Overlap() =>
        new LayoutOverlap(OverlapRelation.SaveFolderContainsBackup, "C:/saves/alpha", "C:/saves/alpha/backups");

    /// <summary>A layout verdict that could not finish.</summary>
    public static LayoutVerdict Unknown() => new LayoutUnknown("Z:/saves/alpha");

    /// <summary>The result a sweep delivers for <paramref name="report"/>.</summary>
    public static GameOutcome Checked(StatusReport report) => StatusChecked.Of(report);
}
