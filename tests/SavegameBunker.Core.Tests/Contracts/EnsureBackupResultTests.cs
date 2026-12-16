using SavegameBunker.Core.Backup;
using SavegameBunker.Core.Catalog;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.Outcomes;
using SavegameBunker.Core.Progress;

namespace SavegameBunker.Core.Tests.Contracts;

/// <summary>
/// CONT-10: <see cref="EnsureBackupResult"/> is a closed union built through factories, read through
/// <see cref="EnsureBackupResult.Match{T}"/>, and <see cref="RestoreGate"/> is the one place that
/// decides whether a restore goes on after its safety copy (OD13, OD20).
/// </summary>
public sealed class EnsureBackupResultTests
{
    private static readonly GameId Game = GameId.Create("some-game")!;

    private static readonly ArchiveName Name = ArchiveName.ForBackup(new DateTimeOffset(2026, 12, 10, 9, 8, 7, TimeSpan.Zero), ArchiveKind.Complete);

    private static BackupArchiveRef Archive { get; } = new(Game, Name, @"D:\Backups\some-game\" + Name.FileName);

    private static readonly UnreadablePath Locked = new("slot1/save.dat", UnreadableReason.SharingViolation);

    /// <summary>One result per case, keyed by the case's name.</summary>
    public static TheoryData<string> CaseNames => new()
    {
        "Created",
        "Reused",
        "Partial",
        "NothingToProtect",
        "Failed",
        "Cancelled",
    };

    private static EnsureBackupResult Build(string caseName) => caseName switch
    {
        "Created" => EnsureBackupResult.Created(Archive),
        "Reused" => EnsureBackupResult.Reused(Archive),
        "Partial" => EnsureBackupResult.Partial(Archive, [Locked]),
        "NothingToProtect" => EnsureBackupResult.NothingToProtect(NothingToProtectReason.SaveFolderMissing),
        "Failed" => EnsureBackupResult.Failed(OperationError.Of(ErrorCode.AllUnreadable, @"C:\Saves\some-game")),
        "Cancelled" => EnsureBackupResult.Cancelled(),
        _ => throw new ArgumentOutOfRangeException(nameof(caseName)),
    };

    /// <summary>Calls Match with a function per case that returns that case's name, so a wrong dispatch shows in the value.</summary>
    private static string Dispatch(EnsureBackupResult result) => result.Match(
        created: _ => "Created",
        reused: _ => "Reused",
        partialBackup: _ => "Partial",
        nothingToProtect: _ => "NothingToProtect",
        failed: _ => "Failed",
        cancelled: _ => "Cancelled");

    [Theory]
    [MemberData(nameof(CaseNames))]
    public void Match_calls_exactly_the_function_of_the_case(string caseName)
    {
        Assert.Equal(caseName, Dispatch(Build(caseName)));
    }

    [Fact]
    public void Each_factory_yields_its_case_type_with_its_payload()
    {
        EnsureBackupCreated created = Assert.IsType<EnsureBackupCreated>(EnsureBackupResult.Created(Archive));
        EnsureBackupReused reused = Assert.IsType<EnsureBackupReused>(EnsureBackupResult.Reused(Archive));
        EnsureBackupPartial partial = Assert.IsType<EnsureBackupPartial>(EnsureBackupResult.Partial(Archive, [Locked]));
        OperationError error = OperationError.Of(ErrorCode.AllUnreadable, "folder");
        EnsureBackupFailed failed = Assert.IsType<EnsureBackupFailed>(EnsureBackupResult.Failed(error));

        Assert.Equal(Archive, created.Archive);
        Assert.Equal(Archive, reused.Archive);
        Assert.Equal(Archive, partial.Archive);
        Assert.Equal([Locked], partial.Unreadable);
        Assert.Same(error, failed.Error);
        Assert.IsType<EnsureBackupNothingToProtect>(EnsureBackupResult.NothingToProtect(NothingToProtectReason.SaveFolderMissing));
        Assert.IsType<EnsureBackupCancelled>(EnsureBackupResult.Cancelled());
    }

    [Fact]
    public void Factories_refuse_a_missing_payload_and_a_partial_that_skipped_nothing()
    {
        Assert.Throws<ArgumentNullException>(() => EnsureBackupResult.Created(null!));
        Assert.Throws<ArgumentNullException>(() => EnsureBackupResult.Reused(null!));
        Assert.Throws<ArgumentNullException>(() => EnsureBackupResult.Failed(null!));
        Assert.Throws<ArgumentNullException>(() => EnsureBackupResult.Partial(Archive, null!));
        Assert.Throws<ArgumentException>(() => EnsureBackupResult.Partial(Archive, []));
    }

    [Theory]
    [InlineData("Created", true)]
    [InlineData("Reused", true)]
    [InlineData("NothingToProtect", true)]
    [InlineData("Partial", false)]
    [InlineData("Failed", false)]
    [InlineData("Cancelled", false)]
    public void RestoreGate_continues_only_when_the_current_saves_are_protected_or_absent(string caseName, bool mayContinue)
    {
        Assert.Equal(mayContinue, RestoreGate.MayContinue(Build(caseName)));
    }

    [Fact]
    public void A_safety_copy_that_found_nothing_readable_stops_the_restore()
    {
        EnsureBackupResult result = EnsureBackupResult.Failed(OperationError.Of(ErrorCode.AllUnreadable, @"C:\Saves\some-game"));

        Assert.False(RestoreGate.MayContinue(result));
    }

    [Fact]
    public void A_safety_copy_that_named_an_unreadable_file_stops_the_restore()
    {
        EnsureBackupResult result = EnsureBackupResult.Failed(OperationError.Of(ErrorCode.SaveFilesUnreadable, @"C:\Saves\some-game\slot1\save.dat"));

        Assert.False(RestoreGate.MayContinue(result));
    }

    [Fact]
    public void RestoreGate_rejects_a_missing_result()
    {
        Assert.Throws<ArgumentNullException>(() => RestoreGate.MayContinue(null!));
    }

    [Fact]
    public void The_restore_safety_copy_preset_disallows_a_partial_archive_and_allows_reuse()
    {
        Assert.False(EnsureBackupOptions.ForRestoreSafetyCopy.AllowPartial);
        Assert.True(EnsureBackupOptions.ForRestoreSafetyCopy.AllowReuse);
    }

    [Fact]
    public void The_backup_presets_keep_a_partial_archive_and_back_up_anyway_never_reuses()
    {
        Assert.True(EnsureBackupOptions.ForBackupButton.AllowPartial);
        Assert.True(EnsureBackupOptions.ForBackupButton.AllowReuse);
        Assert.True(EnsureBackupOptions.ForBackupAnyway.AllowPartial);
        Assert.False(EnsureBackupOptions.ForBackupAnyway.AllowReuse);
    }

    private static readonly BackupNote Reserved = new(BackupNoteKind.LeftOutFolder, ".savegamebunker");

    [Theory]
    [InlineData(NothingToProtectReason.SaveFolderMissing)]
    [InlineData(NothingToProtectReason.SaveFolderEmpty)]
    public void NothingToProtect_names_why_and_still_lets_a_restore_continue(NothingToProtectReason reason)
    {
        EnsureBackupNothingToProtect result = Assert.IsType<EnsureBackupNothingToProtect>(EnsureBackupResult.NothingToProtect(reason));

        Assert.Equal(reason, result.Reason);
        Assert.True(RestoreGate.MayContinue(result));
    }

    [Fact]
    public void Notes_are_empty_unless_given_and_a_reserved_folder_note_carries_its_path()
    {
        Assert.Empty(Assert.IsType<EnsureBackupCreated>(EnsureBackupResult.Created(Archive)).Notes);
        Assert.Empty(Assert.IsType<EnsureBackupReused>(EnsureBackupResult.Reused(Archive)).Notes);
        Assert.Empty(Assert.IsType<EnsureBackupPartial>(EnsureBackupResult.Partial(Archive, [Locked])).Notes);
        Assert.Empty(Assert.IsType<EnsureBackupNothingToProtect>(EnsureBackupResult.NothingToProtect(NothingToProtectReason.SaveFolderEmpty)).Notes);

        Assert.Equal([Reserved], Assert.IsType<EnsureBackupCreated>(EnsureBackupResult.Created(Archive, [Reserved])).Notes);
        Assert.Equal([Reserved], Assert.IsType<EnsureBackupReused>(EnsureBackupResult.Reused(Archive, [Reserved])).Notes);
        Assert.Equal([Reserved], Assert.IsType<EnsureBackupPartial>(EnsureBackupResult.Partial(Archive, [Locked], [Reserved])).Notes);
        EnsureBackupNothingToProtect onlyReserved = Assert.IsType<EnsureBackupNothingToProtect>(
            EnsureBackupResult.NothingToProtect(NothingToProtectReason.SaveFolderEmpty, [Reserved]));
        Assert.Equal([Reserved], onlyReserved.Notes);
        Assert.Equal(".savegamebunker", Assert.Single(onlyReserved.Notes).RelativePath);
    }

    [Fact]
    public void Notes_and_unreadable_paths_are_copied_so_later_changes_to_the_caller_s_list_do_not_alter_the_result()
    {
        List<BackupNote> notes = [Reserved];
        List<UnreadablePath> unreadable = [Locked];
        EnsureBackupCreated created = Assert.IsType<EnsureBackupCreated>(EnsureBackupResult.Created(Archive, notes));
        EnsureBackupFailed failed = Assert.IsType<EnsureBackupFailed>(
            EnsureBackupResult.Failed(OperationError.Of(ErrorCode.AllUnreadable, "folder"), unreadable));

        notes.Clear();
        unreadable.Clear();

        Assert.Single(created.Notes);
        Assert.Single(failed.Unreadable);
    }

    [Fact]
    public void Failed_exposes_the_unreadable_paths_only_when_given()
    {
        OperationError error = OperationError.Of(ErrorCode.AllUnreadable, @"C:\Saves\some-game");

        Assert.Empty(Assert.IsType<EnsureBackupFailed>(EnsureBackupResult.Failed(error)).Unreadable);
        Assert.Equal([Locked], Assert.IsType<EnsureBackupFailed>(EnsureBackupResult.Failed(error, [Locked])).Unreadable);
    }

    [Fact]
    public void The_new_overloads_refuse_missing_lists()
    {
        OperationError error = OperationError.Of(ErrorCode.AllUnreadable, "folder");

        Assert.Throws<ArgumentNullException>(() => EnsureBackupResult.Created(Archive, null!));
        Assert.Throws<ArgumentNullException>(() => EnsureBackupResult.Reused(Archive, null!));
        Assert.Throws<ArgumentNullException>(() => EnsureBackupResult.Partial(Archive, [Locked], null!));
        Assert.Throws<ArgumentNullException>(() => EnsureBackupResult.NothingToProtect(NothingToProtectReason.SaveFolderEmpty, null!));
        Assert.Throws<ArgumentNullException>(() => EnsureBackupResult.Failed(error, null!));
    }

    [Fact]
    public void EnsureBackupRequest_rejects_a_missing_catalog_and_missing_options()
    {
        CatalogLoad catalog = CatalogLoad.FatalLoad("games.json", OperationError.Of(ErrorCode.CatalogUnreadable, "games.json"));

        Assert.Throws<ArgumentNullException>(() => new EnsureBackupRequest(null!, Game, EnsureBackupOptions.ForBackupButton, new OperationId(1)));
        Assert.Throws<ArgumentNullException>(() => new EnsureBackupRequest(catalog, Game, null!, new OperationId(1)));

        EnsureBackupRequest request = new(catalog, Game, EnsureBackupOptions.ForBackupButton, new OperationId(7));
        Assert.Same(catalog, request.Catalog);
        Assert.Equal(new OperationId(7), request.Operation);
    }
}
