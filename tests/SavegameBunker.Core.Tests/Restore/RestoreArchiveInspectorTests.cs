using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Time.Testing;
using SavegameBunker.Core.Backup;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.IO;
using SavegameBunker.Core.Outcomes;
using SavegameBunker.Core.Restore;
using SavegameBunker.Core.Tests.Catalog;
using SavegameBunker.Core.Tests.IO;

namespace SavegameBunker.Core.Tests.Restore;

/// <summary>
/// <see cref="RestoreArchiveInspector"/>: what is refused before the question, from crafted ZIPs (RST-03). Every archive is
/// built in a temp folder; the inspection must classify it from the central directory and the manifest alone, and it must
/// create nothing.
/// </summary>
public sealed class RestoreArchiveInspectorTests : IDisposable
{
    private static readonly DateTime Stamp = new(2026, 12, 11, 8, 0, 0, DateTimeKind.Utc);
    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false);
    private static readonly GameId ThisGame = GameId.Create("this-game")!;

    private readonly TempFolder _temp = new();
    private readonly FakeTimeProvider _clock = new();
    private readonly RestoreArchiveInspector _inspector;

    public RestoreArchiveInspectorTests()
    {
        _inspector = new RestoreArchiveInspector(new PhysicalFileOperations(_clock), _clock);
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public void Dispose() => _temp.Dispose();

    // ------------------------------------------------------------------ limits (BHV-RESTORE-081)

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-081")]
    public async Task More_than_100000_file_entries_is_ArchiveTooLarge_and_no_name_is_looked_at()
    {
        // The first entry is a refused name: counting comes before any name is validated, so the code stays TooLarge.
        string path = ZipOf("big.zip", Names(RestoreArchiveInspector.MaxEntries + 1, firstName: "CON"));

        ArchiveInspection result = await _inspector.InspectAsync(path, ThisGame, Ct);

        AssertRefused(result, ErrorCode.ArchiveTooLarge, path);
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-081")]
    public async Task Exactly_100000_file_entries_plus_folder_entries_reach_the_question()
    {
        string path = ZipOf("cap.zip", [.. Names(RestoreArchiveInspector.MaxEntries), "folder-a/", "folder-b/"]);

        ArchiveInspection result = await _inspector.InspectAsync(path, ThisGame, Ct);

        Assert.Equal(InspectionVerdict.Usable, result.Verdict);
        Assert.Equal(RestoreArchiveInspector.MaxEntries, result.Plan!.Entries.Count);
        Assert.Equal(2, result.Plan.EmptyDirectories.Count);
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-081")]
    public async Task Nine_entries_declaring_33_75_GiB_are_too_large_and_eight_declaring_30_GiB_are_usable_without_reading_a_payload_byte()
    {
        string nine = _temp.Combine("nine.zip");
        WriteDeclaring(nine, entries: 9, declaredBytes: 0xF0000000, zip64: false);
        string eight = _temp.Combine("eight.zip");
        WriteDeclaring(eight, entries: 8, declaredBytes: 0xF0000000, zip64: false);

        AssertRefused(await _inspector.InspectAsync(nine, ThisGame, Ct), ErrorCode.ArchiveTooLarge, nine);

        ArchiveInspection usable = await _inspector.InspectAsync(eight, ThisGame, Ct);
        Assert.Equal(InspectionVerdict.Usable, usable.Verdict);
        Assert.Equal(8L * 0xF0000000, usable.Plan!.Entries.Sum(entry => entry.Length));
        Assert.True(new FileInfo(eight).Length < 4096, "the archive holds no data of the 30 GiB it declares, so none can have been read");
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-165")]
    public void A_very_deep_name_costs_memory_in_step_with_its_length()
    {
        // The two walks over the folders of a name: the order v1 writes, and a file that is also a folder.
        string key = string.Concat(Enumerable.Repeat("a/", 16_000)) + "save.dat";
        FolderTree tree = new();

        long before = GC.GetAllocatedBytesForCurrentThread();
        tree.AddFoldersOf(key);
        int? found = tree.Find(key[..^9]);
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.Equal(16_000, found);
        Assert.True(allocated < 20_000_000, $"{allocated:N0} bytes for a name of {key.Length:N0} characters");
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-165")]
    public void The_status_check_of_an_archive_with_a_very_deep_name_does_not_use_up_the_memory()
    {
        string key = string.Concat(Enumerable.Repeat("a/", 16_000)) + "save.dat";
        string path = ZipOf("deep.zip", [key, ArchivePayload.ManifestEntryName]);
        Manifest manifest = Manifest.Create(ThisGame.Value, "D:/Saves", Stamp, [], [], [], []);
        using ZipArchive zip = ZipFile.OpenRead(path);

        long before = GC.GetAllocatedBytesForCurrentThread();
        OperationError? mismatch = RestoreArchiveInspector.ListMismatch(zip, manifest, path);
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.NotNull(mismatch);
        Assert.True(allocated < 50_000_000, $"{allocated:N0} bytes for a name of {key.Length:N0} characters");
    }

    // ------------------------------------------------------------------ names (BHV-RESTORE-082)

    public static TheoryData<string, ErrorCode> RefusedNames => new()
    {
        { "CON", ErrorCode.ArchiveEntryReservedName },
        { "a.", ErrorCode.ArchiveEntryTrailingDotOrSpace },
        { "a ", ErrorCode.ArchiveEntryTrailingDotOrSpace },
        { "C:x", ErrorCode.ArchiveEntryRooted },
        { "../x", ErrorCode.ArchiveEntryTraversal },
        { "a:b", ErrorCode.ArchiveEntryRooted },
        { "dir/a:b", ErrorCode.ArchiveEntryInvalidCharacter },
    };

    [Theory]
    [MemberData(nameof(RefusedNames))]
    [Trait("Behavior", "BHV-RESTORE-082")]
    public async Task A_name_the_name_rule_refuses_is_refused_with_its_cause_and_nothing_is_created(string name, ErrorCode expected)
    {
        string path = ZipOf("hostile.zip", ["ok.dat", name]);
        string[] before = Everything();

        ArchiveInspection result = await _inspector.InspectAsync(path, ThisGame, Ct);

        Assert.Equal(InspectionVerdict.Refused, result.Verdict);
        Assert.Equal(expected, result.Error!.Code);
        Assert.Equal(before, Everything());
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-082")]
    public async Task A_raw_backslash_in_a_name_is_VerificationFailed_naming_the_entry_in_zip_form()
    {
        string path = ZipOf("backslash.zip", [@"sub\file.dat"]);

        ArchiveInspection result = await _inspector.InspectAsync(path, ThisGame, Ct);

        AssertRefused(result, ErrorCode.VerificationFailed, path);
        Assert.Contains("sub/file.dat", result.Error!.Detail, StringComparison.Ordinal);
    }

    public static TheoryData<string, string, string> DuplicatePairs => new()
    {
        { "dup.dat", "dup.dat", "dup.dat" },
        { "Save.dat", "save.dat", "save.dat" },
    };

    [Theory]
    [MemberData(nameof(DuplicatePairs))]
    [Trait("Behavior", "BHV-RESTORE-082")]
    public async Task Two_names_that_are_equal_under_the_windows_comparison_are_refused_naming_the_pair(string first, string second, string mention)
    {
        string path = ZipOf("dup.zip", [first, second]);

        ArchiveInspection result = await _inspector.InspectAsync(path, ThisGame, Ct);

        AssertRefused(result, ErrorCode.ArchiveCorrupt, path);
        Assert.Contains(mention, result.Error!.Detail, StringComparison.OrdinalIgnoreCase);
        Assert.Contains(first, result.Error.Detail, StringComparison.Ordinal);
        Assert.Contains(second, result.Error.Detail, StringComparison.Ordinal);
    }

    // ------------------------------------------------------------------ membership, empty, version (BHV-RESTORE-083)

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-083")]
    public async Task A_manifest_that_lists_a_file_the_zip_lacks_is_refused()
    {
        string path = V2Zip("lacks.zip", files: [("a.dat", "a")], manifestFiles: [("a.dat", "a"), ("b.dat", "b")]);

        AssertRefused(await _inspector.InspectAsync(path, ThisGame, Ct), ErrorCode.ArchiveCorrupt, path);
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-083")]
    public async Task A_zip_file_the_manifest_does_not_list_is_refused()
    {
        string path = V2Zip("extra.zip", files: [("a.dat", "a"), ("b.dat", "b")], manifestFiles: [("a.dat", "a")]);

        AssertRefused(await _inspector.InspectAsync(path, ThisGame, Ct), ErrorCode.ArchiveCorrupt, path);
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-083")]
    public async Task A_manifest_with_an_unsupported_format_version_is_ArchiveManifestInvalid_before_the_question()
    {
        string path = V2Zip("version.zip", files: [("a.dat", "a")], manifestFiles: [("a.dat", "a")], mutateManifest: json => Regex.Replace(json, "\"version\":\\s*1", "\"version\":2"));

        AssertRefused(await _inspector.InspectAsync(path, ThisGame, Ct), ErrorCode.ArchiveManifestInvalid, path);
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-083")]
    public async Task A_v2_archive_that_matches_its_manifest_is_usable_with_the_manifests_order_times_and_empty_folders()
    {
        string path = V2Zip("good.zip", files: [("z.dat", "z"), ("a/b.dat", "b")], manifestFiles: [("z.dat", "z"), ("a/b.dat", "b")], emptyFolders: ["empty"]);

        ArchiveInspection result = await _inspector.InspectAsync(path, ThisGame, Ct);

        Assert.Equal(InspectionVerdict.Usable, result.Verdict);
        Assert.NotNull(result.Manifest);
        Assert.Equal(["a/b.dat", "z.dat"], result.Plan!.Entries.Select(entry => entry.EntryPath.ZipName));
        Assert.All(result.Plan.Entries, entry => Assert.Equal(Stamp, entry.LastWriteUtc));
        Assert.Equal(["empty/"], result.Plan.EmptyDirectories.Select(directory => directory.ZipName));
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-083")]
    public async Task An_archive_with_no_entries_and_one_with_only_the_reserved_folder_are_ArchiveEmpty()
    {
        string none = ZipOf("none.zip", []);
        string reserved = ZipOf("reserved.zip", [".savegamebunker/"]);

        AssertRefused(await _inspector.InspectAsync(none, ThisGame, Ct), ErrorCode.ArchiveEmpty, none);
        AssertRefused(await _inspector.InspectAsync(reserved, ThisGame, Ct), ErrorCode.ArchiveEmpty, reserved);
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-083")]
    public async Task A_zero_byte_file_entry_alone_is_a_usable_archive()
    {
        string path = ZipOf("zero.zip", ["zero.bin"]);

        ArchiveInspection result = await _inspector.InspectAsync(path, ThisGame, Ct);

        Assert.Equal(InspectionVerdict.Usable, result.Verdict);
        Assert.Equal(0, result.Plan!.Entries.Single().Length);
    }

    // ------------------------------------------------------------------ definitive versus inconclusive (BHV-RESTORE-084)

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-084")]
    public async Task A_zero_byte_file_text_renamed_to_zip_and_half_an_archive_are_ArchiveCorrupt_and_a_missing_file_is_ArchiveNotFound()
    {
        string zero = _temp.Combine("zero-byte.zip");
        await File.WriteAllBytesAsync(zero, [], Ct);
        string text = _temp.Combine("text.zip");
        await File.WriteAllTextAsync(text, "this is not an archive at all, only text that someone renamed", Ct);
        string whole = ZipOf("whole.zip", ["a.dat", "b.dat", "c/d.dat"], dataOf: name => new string('x', 2000) + name);
        byte[] bytes = await File.ReadAllBytesAsync(whole, Ct);
        string half = _temp.Combine("half.zip");
        await File.WriteAllBytesAsync(half, bytes[..(bytes.Length / 2)], Ct);
        string missing = _temp.Combine("missing.zip");

        AssertRefused(await _inspector.InspectAsync(zero, ThisGame, Ct), ErrorCode.ArchiveCorrupt, zero);
        AssertRefused(await _inspector.InspectAsync(text, ThisGame, Ct), ErrorCode.ArchiveCorrupt, text);
        AssertRefused(await _inspector.InspectAsync(half, ThisGame, Ct), ErrorCode.ArchiveCorrupt, half);
        AssertRefused(await _inspector.InspectAsync(missing, ThisGame, Ct), ErrorCode.ArchiveNotFound, missing);
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-084")]
    public async Task An_archive_another_process_holds_is_inconclusive_not_refused()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("platform: file-lock an exclusive handle blocks other opens only on Windows");
        }

        string path = ZipOf("held.zip", ["a.dat"]);
        using FileStream holder = new(path, FileMode.Open, FileAccess.Read, FileShare.None);

        Task<ArchiveInspection> task = _inspector.InspectAsync(path, ThisGame, Ct);
        await CatalogWorld.AdvanceUntilCompletedAsync(_clock, task, Ct);
        ArchiveInspection result = await task;

        Assert.Equal(InspectionVerdict.Inconclusive, result.Verdict);
        Assert.Equal(ErrorCode.ArchiveLocked, result.Error!.Code);
        Assert.Equal([path], result.Error.Arguments);
    }

    // ------------------------------------------------------------------ folder cap, manifest not counted, overflow, clash (BHV-RESTORE-087)

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-087")]
    public async Task More_than_100000_folder_entries_and_no_file_entry_is_ArchiveTooLarge()
    {
        string path = ZipOf("folders.zip", [.. Enumerable.Range(0, RestoreArchiveInspector.MaxFolderEntries + 1).Select(index => $"d{index}/")]);

        AssertRefused(await _inspector.InspectAsync(path, ThisGame, Ct), ErrorCode.ArchiveTooLarge, path);
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-087")]
    public async Task A_v2_archive_with_100000_save_files_plus_its_manifest_is_not_over_the_cap()
    {
        (string Name, string Data)[] files = [.. Names(RestoreArchiveInspector.MaxEntries).Select(name => (name, string.Empty))];
        string path = V2Zip("cap-v2.zip", files: files, manifestFiles: files);

        ArchiveInspection result = await _inspector.InspectAsync(path, ThisGame, Ct);

        Assert.Equal(InspectionVerdict.Usable, result.Verdict);
        Assert.Equal(RestoreArchiveInspector.MaxEntries, result.Plan!.Entries.Count);
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-087")]
    public async Task Two_entries_declaring_nearly_long_MaxValue_never_wrap_the_sum_and_never_throw()
    {
        string path = _temp.Combine("overflow.zip");
        WriteDeclaring(path, entries: 2, declaredBytes: 0x7FFFFFFFFFFFFFF0, zip64: true);

        ArchiveInspection result = await _inspector.InspectAsync(path, ThisGame, Ct);

        Assert.Equal(InspectionVerdict.Refused, result.Verdict);
        Assert.Contains(result.Error!.Code, new[] { ErrorCode.ArchiveTooLarge, ErrorCode.ArchiveCorrupt });
        Assert.Equal([path], result.Error.Arguments);
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-087")]
    public async Task A_file_entry_that_is_also_the_folder_of_another_file_entry_is_refused_naming_both()
    {
        string path = ZipOf("clash.zip", ["a", "a/b"]);

        ArchiveInspection result = await _inspector.InspectAsync(path, ThisGame, Ct);

        AssertRefused(result, ErrorCode.ArchiveCorrupt, path);
        Assert.Contains("a/b", result.Error!.Detail, StringComparison.Ordinal);
        Assert.Contains("'a'", result.Error.Detail, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-087")]
    public async Task A_folder_entry_beside_a_file_below_it_is_usable_the_layout_7_zip_writes()
    {
        string path = ZipOf("sevenzip.zip", ["sub/", "sub/file.dat"]);

        ArchiveInspection result = await _inspector.InspectAsync(path, ThisGame, Ct);

        Assert.Equal(InspectionVerdict.Usable, result.Verdict);
        Assert.Equal(["sub/file.dat"], result.Plan!.Entries.Select(entry => entry.EntryPath.ZipName));
    }

    // ------------------------------------------------------------------ game identity (BHV-RESTORE-088)

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-088")]
    public async Task A_v2_archive_of_another_game_is_ArchiveGameMismatch_and_a_legacy_archive_is_accepted()
    {
        string foreign = V2Zip("foreign.zip", files: [("a.dat", "a")], manifestFiles: [("a.dat", "a")], game: "other-game");
        string legacy = ZipOf("legacy.zip", ["a.dat"]);

        AssertRefused(await _inspector.InspectAsync(foreign, ThisGame, Ct), ErrorCode.ArchiveGameMismatch, foreign);
        Assert.Equal(InspectionVerdict.Usable, (await _inspector.InspectAsync(legacy, ThisGame, Ct)).Verdict);
    }

    // ------------------------------------------------------------------ helpers

    private static void AssertRefused(ArchiveInspection result, ErrorCode code, string archivePath)
    {
        Assert.Equal(InspectionVerdict.Refused, result.Verdict);
        Assert.Equal(code, result.Error!.Code);
        Assert.Equal([archivePath], result.Error.Arguments);
        Assert.Null(result.Plan);
    }

    private string[] Everything() =>
        [.. Directory.EnumerateFileSystemEntries(_temp.Root, "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal)];

    // ------------------------------------------------------------------ a backup warns about what is refused here (BHV-BACKUP-361)

    [Theory]
    [Trait("Behavior", "BHV-BACKUP-361")]
    [InlineData(RestoreArchiveInspector.MaxEntries, 0, false)]
    [InlineData(RestoreArchiveInspector.MaxEntries + 1, 0, true)]
    [InlineData(1, RestoreArchiveInspector.MaxFolderEntries, false)]
    [InlineData(1, RestoreArchiveInspector.MaxFolderEntries + 1, true)]
    public async Task A_backup_warns_about_the_count_of_files_and_empty_folders_the_inspector_refuses(int files, int folders, bool over)
    {
        string[] names = [.. Names(files)];
        string[] empty = [.. Enumerable.Range(0, folders).Select(index => $"d{index}")];
        string path = ZipOf("count.zip", [.. names, .. empty.Select(folder => folder + "/")]);

        ArchiveInspection result = await _inspector.InspectAsync(path, ThisGame, Ct);

        AssertAgree(result, path, ListOf(names.Select(name => (name, 0L)), empty), over);
    }

    [Theory]
    [Trait("Behavior", "BHV-BACKUP-361")]
    [InlineData(RestoreArchiveInspector.MaxTotalBytes, false)]
    [InlineData(RestoreArchiveInspector.MaxTotalBytes + 1, true)]
    public async Task A_backup_warns_about_the_size_the_inspector_refuses(long bytes, bool over)
    {
        string path = _temp.Combine("size.zip");
        WriteDeclaring(path, entries: 1, declaredBytes: bytes, zip64: true);

        ArchiveInspection result = await _inspector.InspectAsync(path, ThisGame, Ct);

        AssertAgree(result, path, ListOf([("big0.dat", bytes)], []), over);
    }

    // The list a backup writes for the same files and empty folders: what the backup engine measures.
    private static Manifest ListOf(IEnumerable<(string Name, long Length)> files, string[] emptyFolders) =>
        Manifest.Create("this-game", "tpl", Stamp, [.. files.Select(file => new ManifestFile(file.Name, file.Length, Stamp, new string('0', 64)))], emptyFolders, [], []);

    private static void AssertAgree(ArchiveInspection result, string path, Manifest list, bool over)
    {
        Assert.Equal(over, RestoreLimits.Applied.AreExceededBy(list));
        if (over)
        {
            AssertRefused(result, ErrorCode.ArchiveTooLarge, path);
        }
        else
        {
            Assert.Equal(InspectionVerdict.Usable, result.Verdict);
        }
    }

    private static IEnumerable<string> Names(int count, string? firstName = null) =>
        Enumerable.Range(0, count).Select(index => index == 0 && firstName is not null ? firstName : $"f{index}.dat");

    // A legacy archive: a name ending in a slash is a folder entry, any other name a file whose text is dataOf(name) (empty by default).
    private string ZipOf(string fileName, IEnumerable<string> names, Func<string, string>? dataOf = null)
    {
        string path = _temp.Combine(fileName);
        using FileStream stream = File.Create(path);
        using ZipArchive zip = new(stream, ZipArchiveMode.Create, leaveOpen: false, Utf8);
        foreach (string name in names)
        {
            ZipArchiveEntry entry = zip.CreateEntry(name, CompressionLevel.NoCompression);
            if (!name.EndsWith('/') && dataOf is not null)
            {
                using Stream target = entry.Open();
                target.Write(Utf8.GetBytes(dataOf(name)));
            }
        }

        return path;
    }

    // A v2 archive: the files it holds, the manifest it claims (they differ for the membership rows), the empty folders and the game.
    private string V2Zip(
        string fileName,
        (string Name, string Data)[] files,
        (string Name, string Data)[] manifestFiles,
        string[]? emptyFolders = null,
        string game = "this-game",
        Func<string, string>? mutateManifest = null)
    {
        Manifest manifest = Manifest.Create(
            game,
            "tpl",
            Stamp,
            [.. manifestFiles.Select(file => new ManifestFile(file.Name, Utf8.GetByteCount(file.Data), Stamp, Convert.ToHexStringLower(SHA256.HashData(Utf8.GetBytes(file.Data)))))],
            emptyFolders ?? [],
            [],
            []);
        string json = Utf8.GetString(ManifestJson.Serialize(manifest));
        byte[] manifestBytes = Utf8.GetBytes(mutateManifest?.Invoke(json) ?? json);

        string path = _temp.Combine(fileName);
        using FileStream stream = File.Create(path);
        using ZipArchive zip = new(stream, ZipArchiveMode.Create, leaveOpen: false, Utf8);
        foreach ((string name, string data) in files)
        {
            using Stream target = zip.CreateEntry(name, CompressionLevel.NoCompression).Open();
            target.Write(Utf8.GetBytes(data));
        }

        foreach (string folder in emptyFolders ?? [])
        {
            zip.CreateEntry(folder + "/", CompressionLevel.NoCompression);
        }

        using (Stream target = zip.CreateEntry(ArchivePayload.ManifestEntryName, CompressionLevel.Optimal).Open())
        {
            target.Write(manifestBytes);
        }

        return path;
    }

    // A well-formed archive whose central directory declares stored files of the given size and holds none of their data:
    // exactly what a zip bomb is, and all a limit check may trust. With zip64 the size sits in the ZIP64 extra field, so it can exceed 4 GiB.
    private static void WriteDeclaring(string path, int entries, long declaredBytes, bool zip64)
    {
        using FileStream stream = File.Create(path);
        using BinaryWriter writer = new(stream, Encoding.ASCII);
        List<uint> offsets = [];
        ushort version = zip64 ? (ushort)45 : (ushort)10;
        for (int index = 0; index < entries; index++)
        {
            offsets.Add((uint)stream.Position);
            byte[] name = Encoding.ASCII.GetBytes($"big{index}.dat");
            writer.Write(0x04034b50u);
            writer.Write(version);
            writer.Write((ushort)0);
            writer.Write((ushort)0);
            writer.Write((ushort)0);
            writer.Write((ushort)0x21);
            writer.Write(0u);
            writer.Write(0u);
            writer.Write(0u);
            writer.Write((ushort)name.Length);
            writer.Write((ushort)0);
            writer.Write(name);
        }

        long directoryStart = stream.Position;
        for (int index = 0; index < entries; index++)
        {
            byte[] name = Encoding.ASCII.GetBytes($"big{index}.dat");
            writer.Write(0x02014b50u);
            writer.Write((ushort)20);
            writer.Write(version);
            writer.Write((ushort)0);
            writer.Write((ushort)0);
            writer.Write((ushort)0);
            writer.Write((ushort)0x21);
            writer.Write(0u);
            writer.Write(zip64 ? 0xFFFFFFFFu : (uint)declaredBytes);
            writer.Write(zip64 ? 0xFFFFFFFFu : (uint)declaredBytes);
            writer.Write((ushort)name.Length);
            writer.Write((ushort)(zip64 ? 20 : 0));
            writer.Write((ushort)0);
            writer.Write((ushort)0);
            writer.Write((ushort)0);
            writer.Write(0u);
            writer.Write(offsets[index]);
            writer.Write(name);
            if (zip64)
            {
                writer.Write((ushort)0x0001);
                writer.Write((ushort)16);
                writer.Write(declaredBytes);
                writer.Write(declaredBytes);
            }
        }

        uint directorySize = (uint)(stream.Position - directoryStart);
        writer.Write(0x06054b50u);
        writer.Write((ushort)0);
        writer.Write((ushort)0);
        writer.Write((ushort)entries);
        writer.Write((ushort)entries);
        writer.Write(directorySize);
        writer.Write((uint)directoryStart);
        writer.Write((ushort)0);
    }
}
