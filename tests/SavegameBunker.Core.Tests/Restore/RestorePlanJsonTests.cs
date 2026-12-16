using System.Text;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Time.Testing;
using SavegameBunker.Core.IO;
using SavegameBunker.Core.Tests.Faults;
using SavegameBunker.Core.Paths;
using SavegameBunker.Core.Restore;
using SavegameBunker.Core.Tests.Backup;
using SavegameBunker.Core.Tests.IO;

namespace SavegameBunker.Core.Tests.Restore;

/// <summary>
/// RST-06, T-05-04: the journal reader treats the file as untrusted. A journal sits in a user-writable folder, may be
/// torn by a crash and is acted on by recovery, so anything the reader cannot prove is ours is refused (row RJ).
/// </summary>
public sealed class RestorePlanJsonTests : IDisposable
{
    private readonly TempFolder _temp = new();

    public void Dispose() => _temp.Dispose();

    private string Target => _temp.Combine("saves", "game");

    private RestorePlan Sample(bool withSafetyArchive = true) => JournalSamples.Plan(_temp.Root, Target, withSafetyArchive: withSafetyArchive);

    private static JournalRead Read(RestorePlan plan) => RestorePlanJson.Parse(RestorePlanJson.Serialize(plan), "journal.json");

    private static void AssertRefused(JournalRead read)
    {
        Assert.Null(read.Plan);
        Assert.NotNull(read.Problem);
        Assert.Contains("journal.json", read.Problem, StringComparison.Ordinal);
    }

    private static JsonObject Json(RestorePlan plan) => JsonNode.Parse(RestorePlanJson.Serialize(plan))!.AsObject();

    private static JournalRead Read(JsonObject json) => RestorePlanJson.Parse(Encoding.UTF8.GetBytes(json.ToJsonString()), "journal.json");

    [Theory]
    [Trait("Behavior", "BHV-RESTORE-051")]
    [InlineData(true)]
    [InlineData(false)]
    public void A_plan_survives_serialization_and_parsing_with_and_without_a_safety_archive(bool withSafetyArchive)
    {
        RestorePlan plan = Sample(withSafetyArchive);

        JournalRead read = Read(plan);

        Assert.Null(read.Problem);
        Assert.Equal(plan, read.Plan);
        Assert.Equal(DateTimeKind.Utc, read.Plan!.CreatedUtc.Kind);
        Assert.Equal(withSafetyArchive, read.Plan.SafetyArchivePath is not null);
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-051")]
    public void The_bytes_are_utf8_without_a_byte_order_mark_and_the_names_follow_the_target()
    {
        RestorePlan plan = Sample();

        byte[] bytes = RestorePlanJson.Serialize(plan);

        Assert.NotEqual(0xEF, bytes[0]);
        Assert.Equal(plan.Target + RestorePlan.StagingMarker + plan.RestoreId, plan.Staging);
        Assert.Equal(plan.Target + RestorePlan.OldMarker + plan.RestoreId, plan.Old);
        Assert.Equal(plan.Target + RestorePlan.TrashMarker + plan.RestoreId, plan.Trash);
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-051")]
    public void A_file_one_byte_over_64_KiB_is_refused_before_it_is_parsed()
    {
        byte[] valid = RestorePlanJson.Serialize(Sample());
        byte[] padded = [.. valid, .. Enumerable.Repeat((byte)' ', RestorePlanJson.MaxBytes + 1 - valid.Length)];
        Assert.Equal(RestorePlanJson.MaxBytes + 1, padded.Length);

        JournalRead read = RestorePlanJson.Parse(padded, "journal.json");

        AssertRefused(read);
        Assert.Contains("size limit", read.Problem, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-051")]
    public void A_truncated_file_the_torn_case_is_refused()
    {
        byte[] valid = RestorePlanJson.Serialize(Sample());

        AssertRefused(RestorePlanJson.Parse(valid.AsSpan(0, valid.Length / 2), "journal.json"));
        AssertRefused(RestorePlanJson.Parse([], "journal.json"));
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-051")]
    public void An_unknown_member_is_refused()
    {
        JsonObject json = Json(Sample());
        json["extra"] = "x";

        AssertRefused(Read(json));
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-051")]
    public void A_missing_member_is_refused_for_every_member_including_the_nullable_ones()
    {
        string[] members = [.. Json(Sample()).Select(member => member.Key)];
        Assert.Equal(16, members.Length);

        foreach (string member in members)
        {
            JsonObject json = Json(Sample());
            json.Remove(member);
            JournalRead read = Read(json);
            Assert.True(read.Plan is null, $"a journal without '{member}' was accepted");
        }
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-051")]
    public void An_unknown_format_or_version_is_refused()
    {
        JsonObject otherFormat = Json(Sample());
        otherFormat["format"] = "savegamebunker-manifest";
        JsonObject version2 = Json(Sample());
        version2["version"] = 2;

        AssertRefused(Read(otherFormat));
        AssertRefused(Read(version2));
    }

    [Theory]
    [Trait("Behavior", "BHV-RESTORE-051")]
    [InlineData("0123456789abcdef0123456789abcde")]
    [InlineData("0123456789abcdef0123456789abcdef0")]
    [InlineData("0123456789ABCDEF0123456789abcdef")]
    [InlineData("0123456789abcdef0123456789abcdeg")]
    public void A_restore_id_that_is_not_32_lower_case_hex_digits_is_refused(string id)
    {
        AssertRefused(Read(JournalSamples.Plan(_temp.Root, Target, id)));
    }

    [Theory]
    [Trait("Behavior", "BHV-RESTORE-051")]
    [InlineData("target")]
    [InlineData("saveFolder")]
    [InlineData("archivePath")]
    [InlineData("safetyArchivePath")]
    [InlineData("backupRoot")]
    public void A_relative_path_is_refused(string member)
    {
        RestorePlan plan = Sample();
        RestorePlan relative = member switch
        {
            // Create derives the three names from the target, so only the target itself is wrong here.
            "target" => RestorePlan.Create(
                plan.RestoreId, plan.Game, plan.DisplayName, plan.CreatedUtc, plan.SaveFolder, "saves/game",
                plan.ArchivePath, plan.ArchiveTakenAt, plan.SafetyArchivePath, plan.BackupRoot, plan.LiveExistedBefore),
            "saveFolder" => plan with { SaveFolder = "saves/game" },
            "archivePath" => plan with { ArchivePath = "backups/a.zip" },
            "safetyArchivePath" => plan with { SafetyArchivePath = "backups/b.zip" },
            _ => plan with { BackupRoot = "backups" },
        };

        AssertRefused(Read(relative));
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-051")]
    public void A_target_with_a_trailing_separator_is_refused_because_its_names_would_sit_inside_it()
    {
        RestorePlan plan = JournalSamples.Plan(_temp.Root, Target + Path.DirectorySeparatorChar);

        AssertRefused(Read(plan));
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-051")]
    public void A_folder_name_that_is_not_target_plus_marker_plus_id_beside_the_target_is_refused()
    {
        RestorePlan plan = Sample();
        string elsewhere = _temp.Combine("elsewhere");

        // For each of the three names: a suffix, another marker, another id, another case, another parent folder.
        (string Member, string Right, string Marker, Func<string, RestorePlan> With)[] names =
        [
            ("Staging", plan.Staging, RestorePlan.StagingMarker, name => plan with { Staging = name }),
            ("Old", plan.Old, RestorePlan.OldMarker, name => plan with { Old = name }),
            ("Trash", plan.Trash, RestorePlan.TrashMarker, name => plan with { Trash = name }),
        ];

        foreach ((string member, string right, string marker, Func<string, RestorePlan> with) in names)
        {
            string[] wrongNames =
            [
                right + "x",
                right.Replace(marker, RestorePlan.StagingMarker == marker ? RestorePlan.OldMarker : RestorePlan.StagingMarker, StringComparison.Ordinal),
                plan.Target + marker + JournalSamples.NewId(),
                right.ToUpperInvariant(),
                Path.Combine(elsewhere, Path.GetFileName(right)),
            ];

            foreach (string wrong in wrongNames)
            {
                Assert.True(Read(with(wrong)).Plan is null, $"{member} '{wrong}' was accepted");
            }
        }
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-051")]
    public void A_safety_archive_for_a_save_folder_that_did_not_exist_is_refused()
    {
        RestorePlan plan = Sample() with { LiveExistedBefore = false };

        AssertRefused(Read(plan));
        Assert.Null(Read(Sample(withSafetyArchive: false) with { LiveExistedBefore = false }).Problem);
    }
}

/// <summary>
/// RST-06, RST-07: how <see cref="JournalStore.ListAsync"/> judges the files in the journals folder and how
/// <see cref="JournalStore.CheckTargetAsync"/> answers "does an interrupted restore own this target". Every test writes
/// the files itself, so a torn or foreign file is exactly what a crash or the user could leave.
/// </summary>
public sealed class JournalListingTests : IDisposable
{
    private readonly TempFolder _temp = new();

    public void Dispose() => _temp.Dispose();

    private string Journals => _temp.Combine("local", "journals");

    private JournalStore Store(IFileOperations? files = null) => Engine(files).Journals;

    private EngineServices Engine(IFileOperations? files = null) => TestEngine.Create(
        new KnownFolderValues(
            _temp.Combine("docs"),
            _temp.Combine("savedgames"),
            _temp.Combine("appdata"),
            _temp.Combine("localappdata"),
            _temp.Combine("profile")),
        files,
        new FakeTimeProvider(),
        new AppLocations(_temp.Combine("app"), _temp.Combine("local")));

    // The first open of path fails as a scanner's lock would; every later open succeeds.
    private static FaultInjectingFileOperations LockedOnce(string path) => new(
        new PhysicalFileOperations(TimeProvider.System),
        FaultPlan.OnRead(path, () => throw new IOException("locked")));

    [Theory]
    [Trait("Behavior", "BHV-RESTORE-053")]
    [InlineData(".json")]
    [InlineData(".json.tmp")]
    public async Task A_journal_that_cannot_be_read_is_never_StagingOnly_and_blocks_a_restore(string extension)
    {
        RestorePlan plan = PlanFor("saves", "game");
        string path = Write(plan.RestoreId + extension, RestorePlanJson.Serialize(plan));

        JournalEntry entry = Assert.Single((await Store(LockedOnce(path)).ListAsync(Ct)).Entries);

        Assert.Equal(JournalCondition.Invalid, entry.Condition);
        Assert.True(entry.Unreadable);
        Assert.Equal(JournalBlock.CannotList, await Store(LockedOnce(path)).CheckTargetAsync(plan.Target, Ct));
        Assert.True(File.Exists(path));
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-053")]
    public async Task A_lone_tmp_that_cannot_be_read_is_prompted_and_never_deleted_silently()
    {
        RestorePlan plan = PlanFor("saves", "game");
        string path = WriteTmp(plan);
        EngineServices engine = Engine(LockedOnce(path));

        JournalEntry entry = Assert.Single((await engine.Recovery.ScanAsync(Ct)).Entries);
        RecoveryAssessment assessment = await engine.Recovery.AssessAsync(entry, null, Ct);

        Assert.False(assessment.Decision.IsSilent);
        Assert.Equal([RecoveryChoice.KeepFolders], assessment.Decision.Choices);
        await Assert.ThrowsAsync<ArgumentException>(() => engine.Recovery.ExecuteAsync(assessment, null, null, Ct));
        Assert.True(File.Exists(path));
    }

    private RestorePlan PlanFor(params string[] target) => JournalSamples.Plan(_temp.Root, _temp.Combine(target));

    private string Write(string name, byte[] bytes)
    {
        Directory.CreateDirectory(Journals);
        string path = Path.Combine(Journals, name);
        File.WriteAllBytes(path, bytes);
        return path;
    }

    private string WriteJson(RestorePlan plan) => Write(plan.RestoreId + ".json", RestorePlanJson.Serialize(plan));

    private string WriteTmp(RestorePlan plan) => Write(plan.RestoreId + ".json.tmp", RestorePlanJson.Serialize(plan));

    private static byte[] Torn(RestorePlan plan)
    {
        byte[] bytes = RestorePlanJson.Serialize(plan);
        return bytes[..(bytes.Length / 2)];
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-052")]
    public async Task A_torn_json_is_invalid_and_listing_leaves_its_bytes_alone()
    {
        RestorePlan plan = PlanFor("saves", "game");
        byte[] torn = Torn(plan);
        string path = Write(plan.RestoreId + ".json", torn);

        JournalListing listing = await Store().ListAsync(Ct);

        JournalEntry entry = Assert.Single(listing.Entries);
        Assert.Equal(JournalCondition.Invalid, entry.Condition);
        Assert.Null(entry.Plan);
        Assert.NotNull(entry.Problem);
        Assert.Equal(torn, await File.ReadAllBytesAsync(path, Ct));
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-052")]
    public async Task A_journals_folder_that_cannot_be_observed_is_not_readable_rather_than_empty()
    {
        WriteJson(PlanFor("saves", "game"));
        using IDisposable _ = SnapshotWalkerTests.DenyRead(_temp.Combine("local"));

        JournalListing listing = await Store().ListAsync(Ct);

        Assert.False(listing.Readable);
        Assert.Empty(listing.Entries);
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-052")]
    public async Task A_json_over_the_size_limit_is_invalid_and_stays_on_disk()
    {
        string path = Write(JournalSamples.NewId() + ".json", new byte[RestorePlanJson.MaxBytes + 1]);

        JournalListing listing = await Store().ListAsync(Ct);

        Assert.Equal(JournalCondition.Invalid, Assert.Single(listing.Entries).Condition);
        Assert.True(File.Exists(path));
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-052")]
    public async Task Two_valid_plans_for_the_same_target_in_another_case_are_both_conflicting_and_a_third_is_not()
    {
        RestorePlan first = JournalSamples.Plan(_temp.Root, _temp.Combine("saves", "game"));
        RestorePlan second = JournalSamples.Plan(_temp.Root, _temp.Combine("SAVES", "GAME"));
        RestorePlan unrelated = PlanFor("saves", "other");
        WriteJson(first);
        WriteJson(second);
        WriteJson(unrelated);

        JournalListing listing = await Store().ListAsync(Ct);

        Assert.Equal(3, listing.Entries.Count);
        Assert.Equal(
            [JournalCondition.Conflicting, JournalCondition.Conflicting],
            listing.Entries.Where(entry => entry.Plan!.RestoreId != unrelated.RestoreId).Select(entry => entry.Condition));
        Assert.Equal(JournalCondition.Valid, listing.Entries.Single(entry => entry.Plan!.RestoreId == unrelated.RestoreId).Condition);
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-052")]
    public async Task A_tmp_file_beside_its_json_is_ignored()
    {
        RestorePlan plan = PlanFor("saves", "game");
        string json = WriteJson(plan);
        WriteTmp(plan);

        JournalListing listing = await Store().ListAsync(Ct);

        JournalEntry entry = Assert.Single(listing.Entries);
        Assert.Equal(json, entry.Path);
        Assert.Equal(JournalCondition.Valid, entry.Condition);
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-053")]
    public async Task A_lone_tmp_holding_a_complete_plan_is_a_valid_journal_whose_path_is_the_tmp_file()
    {
        RestorePlan plan = PlanFor("saves", "game");
        string tmp = WriteTmp(plan);

        JournalListing listing = await Store().ListAsync(Ct);

        JournalEntry entry = Assert.Single(listing.Entries);
        Assert.Equal(JournalCondition.Valid, entry.Condition);
        Assert.Equal(tmp, entry.Path);
        Assert.EndsWith(".json.tmp", entry.Path, StringComparison.Ordinal);
        Assert.Equal(plan, entry.Plan);
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-053")]
    public async Task A_lone_tmp_holding_half_a_plan_is_staging_only_and_stays_on_disk()
    {
        RestorePlan plan = PlanFor("saves", "game");
        byte[] torn = Torn(plan);
        string tmp = Write(plan.RestoreId + ".json.tmp", torn);

        JournalListing listing = await Store().ListAsync(Ct);

        JournalEntry entry = Assert.Single(listing.Entries);
        Assert.Equal(JournalCondition.StagingOnly, entry.Condition);
        Assert.Null(entry.Plan);
        Assert.Equal(torn, await File.ReadAllBytesAsync(tmp, Ct));
    }

    [Theory]
    [Trait("Behavior", "BHV-RESTORE-053")]
    [InlineData("exact")]
    [InlineData("other case")]
    [InlineData("lone tmp")]
    [InlineData("conflicting pair")]
    public async Task A_valid_or_conflicting_journal_naming_the_target_blocks_it(string how)
    {
        string target = _temp.Combine("saves", "game");
        RestorePlan plan = JournalSamples.Plan(_temp.Root, how == "other case" ? _temp.Combine("SAVES", "Game") : target);
        if (how == "lone tmp")
        {
            WriteTmp(plan);
        }
        else
        {
            WriteJson(plan);
        }

        if (how == "conflicting pair")
        {
            WriteJson(JournalSamples.Plan(_temp.Root, target.ToUpperInvariant()));
        }

        Assert.Equal(JournalBlock.OpenJournal, await Store().CheckTargetAsync(target, Ct));
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-053")]
    public async Task A_journal_naming_another_target_an_invalid_journal_and_a_torn_lone_tmp_block_nothing()
    {
        string target = _temp.Combine("saves", "game");
        WriteJson(PlanFor("saves", "other"));
        Write(JournalSamples.NewId() + ".json", Torn(PlanFor("saves", "game")));
        Write(JournalSamples.NewId() + ".json.tmp", Torn(PlanFor("saves", "game")));

        Assert.Equal(JournalBlock.None, await Store().CheckTargetAsync(target, Ct));
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-053")]
    public async Task A_missing_journals_folder_blocks_nothing_and_a_file_in_its_place_cannot_be_listed()
    {
        string target = _temp.Combine("saves", "game");
        Assert.Equal(JournalBlock.None, await Store().CheckTargetAsync(target, Ct));

        Directory.CreateDirectory(_temp.Combine("local"));
        await File.WriteAllTextAsync(Journals, "not a folder", Ct);

        JournalListing listing = await Store().ListAsync(Ct);
        Assert.False(listing.Readable);
        Assert.Empty(listing.Entries);
        Assert.Equal(JournalBlock.CannotList, await Store().CheckTargetAsync(target, Ct));
    }
}
