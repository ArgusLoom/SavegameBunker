using System.Globalization;
using SavegameBunker.App.Properties;
using SavegameBunker.App.ViewModels;
using SavegameBunker.Core.Backup;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.Outcomes;

namespace SavegameBunker.App.Tests.ViewModels;

/// <summary>
/// APP-06, T-07-25: the one function that turns the results of a bulk backup into the five counts of PA-05. Every result, and every
/// <see cref="ErrorCode"/> a failure can carry, lands in exactly one count, so the five add up to the games of the run.
/// </summary>
public sealed class BulkSummaryTests
{
    private static readonly GameId A = GameId.Create("a")!;
    private static readonly GameId B = GameId.Create("b")!;
    private static readonly GameId C = GameId.Create("c")!;

    private static readonly ErrorCode[] Blocking =
    [
        ErrorCode.LayoutSaveFolderContainsBackup,
        ErrorCode.LayoutSaveFolderInsideBackup,
        ErrorCode.LayoutUnknown,
        ErrorCode.BackupRootUnavailable,
    ];

    public static TheoryData<string> EveryErrorCode() => [.. Enum.GetNames<ErrorCode>()];

    public static TheoryData<string> EveryOtherCase() => ["created", "reused", "partial", "nothing-missing", "nothing-empty", "cancelled"];

    private static BackupArchiveRef Archive(GameId game) =>
        new(game, ArchiveName.ForBackup(new DateTimeOffset(2026, 12, 1, 21, 14, 0, TimeSpan.Zero), ArchiveKind.Complete), "C:/fake/backups/" + game.Value + "/a.zip");

    private static EnsureBackupResult Created(GameId game) => EnsureBackupResult.Created(Archive(game));

    private static EnsureBackupResult Failed(ErrorCode code) => EnsureBackupResult.Failed(OperationError.Of(code));

    [Theory]
    [MemberData(nameof(EveryErrorCode))]
    [Trait("Behavior", "BHV-UI-158")]
    public void Every_error_code_of_a_failure_adds_exactly_one_count_and_only_the_layout_codes_and_a_missing_backup_folder_block(string name)
    {
        var code = Enum.Parse<ErrorCode>(name);

        BulkCounts counts = BulkSummary.Count([Failed(code)]);

        Assert.Equal(1, counts.Games);
        Assert.Equal(0, counts.BackedUp + counts.AlreadyUpToDate + counts.Cancelled + counts.Incomplete);
        Assert.Equal(Blocking.Contains(code) ? 1 : 0, counts.Blocked);
        Assert.Equal(Blocking.Contains(code) ? 0 : 1, counts.Failed);
    }

    [Theory]
    [MemberData(nameof(EveryOtherCase))]
    [Trait("Behavior", "BHV-UI-158")]
    public void Every_other_result_adds_one_count_to_its_kind_and_only_a_partial_archive_adds_incomplete(string name)
    {
        EnsureBackupResult result = name switch
        {
            "created" => Created(A),
            "reused" => EnsureBackupResult.Reused(Archive(A)),
            "partial" => EnsureBackupResult.Partial(Archive(A), [new UnreadablePath("a.sav", UnreadableReason.SharingViolation)]),
            "nothing-missing" => EnsureBackupResult.NothingToProtect(NothingToProtectReason.SaveFolderMissing),
            "nothing-empty" => EnsureBackupResult.NothingToProtect(NothingToProtectReason.SaveFolderEmpty),
            _ => EnsureBackupResult.Cancelled(),
        };

        BulkCounts counts = BulkSummary.Count([result]);

        BulkCounts expected = name switch
        {
            "created" => new BulkCounts(1, 0, 0, 0, 0, 0),
            "partial" => new BulkCounts(1, 0, 0, 0, 0, 1),
            "cancelled" => new BulkCounts(0, 0, 0, 0, 1, 0),
            _ => new BulkCounts(0, 1, 0, 0, 0, 0),
        };
        Assert.Equal(expected, counts);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-158")]
    public void The_five_counts_add_up_to_the_games_of_the_run_and_incomplete_is_a_suffix_that_adds_nothing()
    {
        EnsureBackupResult[] run =
        [
            Created(A),
            EnsureBackupResult.Partial(Archive(B), [new UnreadablePath("a.sav", UnreadableReason.AccessDenied)]),
            EnsureBackupResult.Reused(Archive(C)),
            Failed(ErrorCode.WriteFailed),
            Failed(ErrorCode.LayoutUnknown),
            EnsureBackupResult.Cancelled(),
            EnsureBackupResult.Cancelled(),
        ];

        BulkCounts counts = BulkSummary.Count(run);

        Assert.Equal(new BulkCounts(2, 1, 1, 1, 2, 1), counts);
        Assert.Equal(run.Length, counts.Games);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-158")]
    public void The_line_words_the_five_counts_and_adds_incomplete_only_when_a_game_ended_partial()
    {
        CultureInfo culture = CultureInfo.CurrentCulture;

        Assert.Equal(
            "This run: 2 backed up \u00B7 1 already up to date \u00B7 0 blocked \u00B7 0 failed \u00B7 0 cancelled",
            BulkSummary.Line(new BulkCounts(2, 1, 0, 0, 0, 0), culture));
        Assert.Equal(
            "This run: 2 backed up \u00B7 1 already up to date \u00B7 0 blocked \u00B7 0 failed \u00B7 0 cancelled \u00B7 1 incomplete",
            BulkSummary.Line(new BulkCounts(2, 1, 0, 0, 0, 1), culture));
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-158")]
    public void The_overall_bytes_are_the_known_save_sizes_and_a_game_of_unknown_size_counts_when_its_first_report_names_it()
    {
        var run = new BulkRun([new BulkTarget(A, "A", 100), new BulkTarget(B, "B", null), new BulkTarget(C, "C", 300)]);

        Assert.Equal(400, run.TotalBytes);
        run.Learn(B, 50);
        Assert.Equal(450, run.TotalBytes);
        run.Learn(A, 999);
        Assert.Equal(450, run.TotalBytes);

        run.Add(A, Created(A));
        run.Add(B, EnsureBackupResult.Cancelled());
        Assert.Equal(100, run.FinishedBytes);
        Assert.Equal([1, 2, 3, 0], new[] { A, B, C, GameId.Create("other")! }.Select(run.PlaceOf));
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-158")]
    public void A_game_without_a_result_counts_as_cancelled_and_the_failed_games_are_named_in_run_order()
    {
        var run = new BulkRun([new BulkTarget(A, "Alpha", 1), new BulkTarget(B, "Beta", 1), new BulkTarget(C, "Gamma", 1)]);
        run.Add(A, Failed(ErrorCode.WriteFailed));
        run.Add(B, Failed(ErrorCode.LayoutSaveFolderInsideBackup));

        BulkRunResult result = run.Finish();

        Assert.Equal(new BulkCounts(0, 0, 1, 1, 1, 0), result.Counts);
        Assert.Equal(["Alpha"], result.FailedNames);
    }
}
