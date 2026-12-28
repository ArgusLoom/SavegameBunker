using SavegameBunker.Core.Catalog;
using SavegameBunker.Core.Outcomes;

namespace SavegameBunker.Core.Tests.Catalog;

/// <summary>
/// The catalog writer rules D-01 to D-07 and CAT-05 against the real engine, one discriminating test per
/// decision: each fails when its rule is removed, reordered or weakened. They sit on the session because
/// the session is the unit the rules name.
/// </summary>
public sealed class CatalogWriterTests : IDisposable
{
    private readonly CatalogWorld _world = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public void Dispose() => _world.Dispose();

    /// <summary>The loaded data plus one added game, which is what an "Add game" save sends.</summary>
    private static CatalogData WithGame(CatalogSession session, CatalogWorld world, string id) =>
        new(
            session.Current.Data.BackupRootTemplate,
            [.. session.Current.Data.Games, new CatalogGame(id, id, CatalogWorld.Slash(world.SaveFolder(id)))]);

    private static CatalogEdit AddOf(string name) => new(CatalogEditKind.AddGame, name, 1);

    [Fact]
    [Trait("Behavior", "BHV-CATALOG-068")]
    public async Task Fields_the_app_does_not_know_survive_a_save()
    {
        string save = CatalogWorld.Slash(_world.SaveFolder("alpha"));
        await _world.WriteAsync($$"""{ "future": { "a": [1, null] }, "games": [ { "id": "alpha", "displayName": "Alpha", "note": "mine", "saveDirTemplate": "{{save}}" } ] }""", Ct);
        var session = await _world.Engine().Catalog.OpenAsync(_world.CatalogPath, Ct);
        CatalogData data = session.Current.Data;

        var result = await session.SaveAsync(
            data with { Games = [new CatalogGame("ember", "Ember", CatalogWorld.Slash(_world.SaveFolder("ember"))), .. data.Games.Select(game => game with { DisplayName = "Zeta" })] },
            AddOf("Ember"),
            Ct);

        Assert.True(result.IsSaved);
        using var written = System.Text.Json.JsonDocument.Parse(await _world.ReadAsync(Ct));
        Assert.Equal("[1, null]", written.RootElement.GetProperty("future").GetProperty("a").GetRawText().ReplaceLineEndings("").Replace(" ", "", StringComparison.Ordinal).Replace(",", ", ", StringComparison.Ordinal));
        var games = written.RootElement.GetProperty("games");
        Assert.False(games[0].TryGetProperty("note", out _));
        Assert.Equal("mine", games[1].GetProperty("note").GetString());
    }

    [Fact]
    [Trait("Behavior", "BHV-CATALOG-039")]
    public async Task An_edit_between_load_and_save_is_refused_and_the_external_bytes_survive()
    {
        await _world.WriteAsync(_world.Standard("alpha"), Ct);
        var session = await _world.Engine().Catalog.OpenAsync(_world.CatalogPath, Ct);
        await _world.WriteAsync(_world.Standard("alpha", "external"), Ct);
        var external = await _world.ReadAsync(Ct);

        var result = await session.SaveAsync(WithGame(session, _world, "ember"), AddOf("ember"), Ct);

        Assert.False(result.IsSaved);
        Assert.Equal(ErrorCode.CatalogChangedExternally, result.Error!.Code);
        Assert.Equal(external, await _world.ReadAsync(Ct));
        Assert.Equal(["games.json"], _world.CatalogFolderFiles());
    }

    [Fact]
    [Trait("Behavior", "BHV-CATALOG-060")]
    public async Task A_hand_edit_saved_while_the_overlap_check_is_running_is_refused_and_survives()
    {
        await _world.WriteAsync(_world.Standard("alpha"), Ct);
        using var entered = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        var armed = 0;
        var blocked = 0;
        var canonicalizer = new ScriptedCanonicalizer((path, _) =>
        {
            // Holds the first resolve after arming, which is the one the overlap check makes.
            if (Volatile.Read(ref armed) == 1 && Interlocked.Exchange(ref blocked, 1) == 0)
            {
                entered.Set();
                release.Wait(TimeSpan.FromSeconds(30));
            }

            return path;
        });
        var session = await _world.Engine(canonicalizer: canonicalizer).Catalog.OpenAsync(_world.CatalogPath, Ct);
        Volatile.Write(ref armed, 1);

        var save = session.SaveAsync(WithGame(session, _world, "ember"), AddOf("ember"), Ct);
        try
        {
            Assert.True(await Task.Run(() => entered.Wait(TimeSpan.FromSeconds(30)), Ct), "the overlap check never reached the canonicalizer");
            Assert.False(save.IsCompleted);
            await _world.WriteAsync(_world.Standard("alpha", "external"), Ct);
        }
        finally
        {
            release.Set();
        }

        var external = await _world.ReadAsync(Ct);
        var result = await save;

        Assert.False(result.IsSaved);
        Assert.Equal(ErrorCode.CatalogChangedExternally, result.Error!.Code);
        Assert.Equal(external, await _world.ReadAsync(Ct));
        Assert.Equal(["games.json"], _world.CatalogFolderFiles());
        Assert.Equal(["alpha", "external"], session.Current.Data.Games.Select(g => g.Id).Order().ToArray());
    }

    [Fact]
    [Trait("Behavior", "BHV-CATALOG-061")]
    public async Task A_game_the_next_load_would_drop_is_refused_before_anything_is_written()
    {
        await _world.WriteAsync(_world.Standard("alpha"), Ct);
        var before = await _world.ReadAsync(Ct);
        var session = await _world.Engine().Catalog.OpenAsync(_world.CatalogPath, Ct);
        var folder = CatalogWorld.Slash(_world.SaveFolder("x"));
        CatalogGame[][] invalid =
        [
            [new CatalogGame("Upper", "Upper", folder)],
            [new CatalogGame("con", "Reserved", folder)],
            [new CatalogGame("", "No id", folder)],
            [new CatalogGame("ember", "Ember", folder), new CatalogGame("EMBER", "Again", folder)],
            [new CatalogGame("ember", " ", folder)],
            [new CatalogGame("ember", "Ember", " ")],
        ];
        int[] positions = [1, 1, 1, 2, 1, 1];

        for (var i = 0; i < invalid.Length; i++)
        {
            var result = await session.SaveAsync(new CatalogData(session.Current.Data.BackupRootTemplate, invalid[i]), edit: null, Ct);

            Assert.False(result.IsSaved);
            Assert.Equal(ErrorCode.CatalogInvalidEntry, result.Error!.Code);
            Assert.Equal(positions[i].ToString(System.Globalization.CultureInfo.InvariantCulture), result.Error.Arguments[1]);
            Assert.Equal(before, await _world.ReadAsync(Ct));
            Assert.Equal(["games.json"], _world.CatalogFolderFiles());
        }

        // The refusals changed nothing in the session: a valid save still goes through.
        Assert.True((await session.SaveAsync(WithGame(session, _world, "ember"), AddOf("ember"), Ct)).IsSaved);
    }

    [Fact]
    [Trait("Behavior", "BHV-CATALOG-064")]
    public async Task A_cancelled_reload_keeps_the_previous_baseline_so_the_next_save_is_not_refused()
    {
        await _world.WriteAsync(_world.Standard("alpha"), Ct);
        using var cts = new CancellationTokenSource();
        var armed = 0;
        var canonicalizer = new ScriptedCanonicalizer((path, _) =>
        {
            if (Volatile.Read(ref armed) == 1)
            {
                cts.Cancel();
            }

            return path;
        });
        var session = await _world.Engine(canonicalizer: canonicalizer).Catalog.OpenAsync(_world.CatalogPath, Ct);
        Volatile.Write(ref armed, 1);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => session.ReloadAsync(cts.Token));
        Volatile.Write(ref armed, 0);

        Assert.Null(session.Current.Fatal);
        Assert.True((await session.SaveAsync(WithGame(session, _world, "ember"), AddOf("ember"), Ct)).IsSaved);
    }

    [Fact]
    [Trait("Behavior", "BHV-CATALOG-040")]
    public async Task After_a_refusal_the_session_shows_the_external_content_and_lacks_the_refused_game()
    {
        await _world.WriteAsync(_world.Standard("alpha"), Ct);
        var session = await _world.Engine().Catalog.OpenAsync(_world.CatalogPath, Ct);
        await _world.WriteAsync(_world.Standard("alpha", "external"), Ct);

        var result = await session.SaveAsync(WithGame(session, _world, "ember"), AddOf("ember"), Ct);

        Assert.Equal(CatalogEditKind.AddGame, result.Edit!.Kind);
        Assert.Equal(["alpha", "external"], session.Current.Data.Games.Select(g => g.Id).Order().ToArray());
        Assert.DoesNotContain(session.Current.Data.Games, g => g.Id == "ember");
    }

    [Fact]
    [Trait("Behavior", "BHV-CATALOG-041")]
    public async Task The_first_write_creates_a_bak_with_the_original_bytes()
    {
        await _world.WriteAsync(_world.Standard("alpha"), Ct);
        var original = await _world.ReadAsync(Ct);
        var session = await _world.Engine().Catalog.OpenAsync(_world.CatalogPath, Ct);

        var result = await session.SaveAsync(WithGame(session, _world, "ember"), AddOf("ember"), Ct);

        Assert.True(result.IsSaved);
        Assert.Equal(original, await File.ReadAllBytesAsync(_world.CatalogPath + ".bak", Ct));
        Assert.NotEqual(original, await _world.ReadAsync(Ct));
    }

    [Fact]
    [Trait("Behavior", "BHV-CATALOG-042")]
    public async Task A_second_write_in_the_same_session_leaves_the_bak_unchanged()
    {
        await _world.WriteAsync(_world.Standard("alpha"), Ct);
        var original = await _world.ReadAsync(Ct);
        var session = await _world.Engine().Catalog.OpenAsync(_world.CatalogPath, Ct);
        Assert.True((await session.SaveAsync(WithGame(session, _world, "ember"), AddOf("ember"), Ct)).IsSaved);

        var second = await session.SaveAsync(WithGame(session, _world, "cinder"), AddOf("cinder"), Ct);

        Assert.True(second.IsSaved);
        Assert.Equal(original, await File.ReadAllBytesAsync(_world.CatalogPath + ".bak", Ct));
    }

    [Fact]
    [Trait("Behavior", "BHV-CATALOG-065")]
    public async Task A_hand_edit_adopted_by_a_reload_gets_its_own_safety_copy_on_the_next_write()
    {
        await _world.WriteAsync(_world.Standard("alpha"), Ct);
        var session = await _world.Engine().Catalog.OpenAsync(_world.CatalogPath, Ct);
        Assert.True((await session.SaveAsync(WithGame(session, _world, "ember"), AddOf("ember"), Ct)).IsSaved);
        await _world.WriteAsync(_world.Standard("alpha", "ember", "external"), Ct);
        var handEdit = await _world.ReadAsync(Ct);

        var refused = await session.SaveAsync(WithGame(session, _world, "cinder"), AddOf("cinder"), Ct);
        Assert.Equal(ErrorCode.CatalogChangedExternally, refused.Error!.Code);
        Assert.Equal(handEdit, await File.ReadAllBytesAsync(_world.CatalogPath, Ct));
        var repeated = await session.SaveAsync(WithGame(session, _world, "cinder"), AddOf("cinder"), Ct);

        Assert.True(repeated.IsSaved);
        Assert.Equal(handEdit, await File.ReadAllBytesAsync(_world.CatalogPath + ".bak", Ct));
    }

    [Fact]
    [Trait("Behavior", "BHV-CATALOG-066")]
    public async Task A_reload_that_finds_the_bytes_it_wrote_leaves_the_bak_holding_the_pre_session_file()
    {
        await _world.WriteAsync(_world.Standard("alpha"), Ct);
        var original = await _world.ReadAsync(Ct);
        var session = await _world.Engine().Catalog.OpenAsync(_world.CatalogPath, Ct);
        Assert.True((await session.SaveAsync(WithGame(session, _world, "ember"), AddOf("ember"), Ct)).IsSaved);

        await session.ReloadAsync(Ct);
        Assert.True((await session.SaveAsync(WithGame(session, _world, "cinder"), AddOf("cinder"), Ct)).IsSaved);

        Assert.Equal(original, await File.ReadAllBytesAsync(_world.CatalogPath + ".bak", Ct));
    }

    [Fact]
    [Trait("Behavior", "BHV-CATALOG-043")]
    public async Task A_new_sessions_first_write_replaces_an_older_bak()
    {
        await _world.WriteAsync(_world.Standard("alpha"), Ct);
        var engine = _world.Engine();
        var first = await engine.Catalog.OpenAsync(_world.CatalogPath, Ct);
        Assert.True((await first.SaveAsync(WithGame(first, _world, "ember"), AddOf("ember"), Ct)).IsSaved);
        var afterFirst = await _world.ReadAsync(Ct);

        var second = await engine.Catalog.OpenAsync(_world.CatalogPath, Ct);
        Assert.True((await second.SaveAsync(WithGame(second, _world, "cinder"), AddOf("cinder"), Ct)).IsSaved);

        Assert.Equal(afterFirst, await File.ReadAllBytesAsync(_world.CatalogPath + ".bak", Ct));
    }

    [Fact]
    [Trait("Behavior", "BHV-CATALOG-044")]
    public async Task A_seeded_catalog_has_no_bak_until_its_first_write_which_keeps_the_seed()
    {
        var session = await _world.Engine().Catalog.OpenAsync(_world.CatalogPath, Ct);
        Assert.True(session.Current.Seeded);
        Assert.False(File.Exists(_world.CatalogPath + ".bak"));
        var seed = await _world.ReadAsync(Ct);

        var result = await session.SaveAsync(WithGame(session, _world, "ember"), AddOf("ember"), Ct);

        Assert.True(result.IsSaved);
        Assert.Equal(seed, await File.ReadAllBytesAsync(_world.CatalogPath + ".bak", Ct));
    }

    [Fact]
    [Trait("Behavior", "BHV-CATALOG-045")]
    public async Task Damaged_entries_block_the_save_with_their_lines_but_an_unresolvable_backup_root_does_not()
    {
        const string Damaged = """
            // note
            {
              "backupRoot": "x",
              "games": [
                { "id": "alpha", "displayName": "alpha", "saveDirTemplate": "x" },
                { "displayName": "No Id", "saveDirTemplate": "x" },
                { "id": "gamma", "saveDirTemplate": "x" },
              ]
            }
            """;
        await _world.WriteAsync(Damaged, Ct);
        var before = await _world.ReadAsync(Ct);
        var session = await _world.Engine().Catalog.OpenAsync(_world.CatalogPath, Ct);

        var result = await session.SaveAsync(WithGame(session, _world, "ember"), AddOf("ember"), Ct);

        Assert.Equal(ErrorCode.CatalogHasDamagedEntries, result.Error!.Code);
        Assert.Equal([6, 7], result.DamagedLines);
        Assert.Equal(before, await _world.ReadAsync(Ct));
        Assert.False(File.Exists(_world.CatalogPath + ".bak"));

        // Only the backup root is unresolvable: the entries are intact, so nothing is lost by a rewrite.
        await _world.WriteAsync(
            """{ "backupRoot": "%SGB_SURELY_UNSET_VARIABLE%/b", "games": [ { "id": "alpha", "displayName": "alpha", "saveDirTemplate": "x" } ] }""",
            Ct);
        var rootOnly = await session.ReloadAsync(Ct);
        Assert.Contains(rootOnly.Problems, p => p.Kind == CatalogProblemKind.UnresolvableBackupRoot);
        var saved = await session.SaveAsync(rootOnly.Data, edit: null, Ct);
        Assert.True(saved.IsSaved);
    }

    [Fact]
    [Trait("Behavior", "BHV-CATALOG-046")]
    public async Task A_clean_reload_lifts_the_damaged_entry_block_and_the_save_then_succeeds()
    {
        await _world.WriteAsync("""{ "games": [ { "displayName": "No Id", "saveDirTemplate": "x" } ] }""", Ct);
        var session = await _world.Engine().Catalog.OpenAsync(_world.CatalogPath, Ct);
        Assert.Equal(
            ErrorCode.CatalogHasDamagedEntries,
            (await session.SaveAsync(session.Current.Data, edit: null, Ct)).Error!.Code);

        await _world.WriteAsync(_world.Standard("alpha"), Ct);
        var reloaded = await session.ReloadAsync(Ct);
        var result = await session.SaveAsync(WithGame(session, _world, "ember"), AddOf("ember"), Ct);

        Assert.Empty(reloaded.Problems);
        Assert.True(result.IsSaved);
    }

    [Fact]
    [Trait("Behavior", "BHV-CATALOG-058")]
    public async Task A_fix_on_disk_without_a_reload_gives_the_changed_refusal_first_and_the_next_save_succeeds()
    {
        await _world.WriteAsync("""{ "games": [ { "displayName": "No Id", "saveDirTemplate": "x" } ] }""", Ct);
        var session = await _world.Engine().Catalog.OpenAsync(_world.CatalogPath, Ct);
        Assert.NotEmpty(session.Current.Problems);
        await _world.WriteAsync(_world.Standard("alpha"), Ct);

        // D-01 runs before D-06: the file is not what this session loaded, so the answer is "changed",
        // and the reload it triggers is what clears the damage.
        var refused = await session.SaveAsync(WithGame(session, _world, "ember"), AddOf("ember"), Ct);

        Assert.Equal(ErrorCode.CatalogChangedExternally, refused.Error!.Code);
        Assert.Empty(session.Current.Problems);
        Assert.Equal(["alpha"], session.Current.Data.Games.Select(g => g.Id).ToArray());
        Assert.True((await session.SaveAsync(WithGame(session, _world, "ember"), AddOf("ember"), Ct)).IsSaved);
    }

    [Fact]
    [Trait("Behavior", "BHV-CATALOG-047")]
    public async Task A_malformed_catalogs_session_refuses_every_save_and_the_file_keeps_its_bytes()
    {
        await _world.WriteAsync("{ \"games\": [ this is not json", Ct);
        var before = await _world.ReadAsync(Ct);
        var session = await _world.Engine().Catalog.OpenAsync(_world.CatalogPath, Ct);
        Assert.Equal(ErrorCode.CatalogMalformed, session.Current.Fatal!.Code);

        var first = await session.SaveAsync(new CatalogData(null, []), edit: null, Ct);
        var second = await session.SaveAsync(new CatalogData(null, []), edit: null, Ct);

        Assert.False(first.IsSaved);
        Assert.False(second.IsSaved);
        Assert.Equal(before, await _world.ReadAsync(Ct));
        Assert.Equal(["games.json"], _world.CatalogFolderFiles());
    }

    [Fact]
    [Trait("Behavior", "BHV-CATALOG-048")]
    public async Task An_externally_deleted_catalog_refuses_the_save_and_the_session_is_seeded_again()
    {
        await _world.WriteAsync(_world.Standard("alpha"), Ct);
        var session = await _world.Engine().Catalog.OpenAsync(_world.CatalogPath, Ct);
        File.Delete(_world.CatalogPath);

        var result = await session.SaveAsync(WithGame(session, _world, "ember"), AddOf("ember"), Ct);

        Assert.Equal(ErrorCode.CatalogChangedExternally, result.Error!.Code);
        Assert.True(session.Current.Seeded);
        Assert.Empty(session.Current.Data.Games);
        Assert.True(File.Exists(_world.CatalogPath));
    }

    [Fact]
    [Trait("Behavior", "BHV-CATALOG-049")]
    public async Task A_symlinked_catalog_is_written_at_its_target_and_the_link_stays_a_link()
    {
        var targetDirectory = _world.Combine("elsewhere");
        Directory.CreateDirectory(targetDirectory);
        var target = Path.Combine(targetDirectory, "real.json");
        await File.WriteAllTextAsync(target, _world.Standard("alpha"), Ct);
        var link = Path.Combine(_world.CatalogDirectory, "link.json");
        try
        {
            File.CreateSymbolicLink(link, target);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Assert.Skip("platform: symlink could not be created (" + ex.GetType().Name + ")");
        }

        var original = await File.ReadAllBytesAsync(target, Ct);
        var session = await _world.Engine().Catalog.OpenAsync(link, Ct);
        var result = await session.SaveAsync(WithGame(session, _world, "ember"), AddOf("ember"), Ct);

        Assert.True(result.IsSaved);
        Assert.NotNull(new FileInfo(link).LinkTarget);
        Assert.NotEqual(original, await File.ReadAllBytesAsync(target, Ct));
        Assert.Equal(original, await File.ReadAllBytesAsync(target + ".bak", Ct));
        Assert.False(File.Exists(link + ".bak"));
    }

    [Fact]
    [Trait("Behavior", "BHV-CATALOG-050")]
    public async Task A_read_only_catalog_gives_a_write_failure_and_keeps_its_bytes_with_no_bak()
    {
        await _world.WriteAsync(_world.Standard("alpha"), Ct);
        var before = await _world.ReadAsync(Ct);
        var session = await _world.Engine().Catalog.OpenAsync(_world.CatalogPath, Ct);
        File.SetAttributes(_world.CatalogPath, FileAttributes.ReadOnly);
        try
        {
            var result = await session.SaveAsync(WithGame(session, _world, "ember"), AddOf("ember"), Ct);

            Assert.Equal(ErrorCode.CatalogWriteFailed, result.Error!.Code);
            Assert.Equal(before, await _world.ReadAsync(Ct));
            Assert.False(File.Exists(_world.CatalogPath + ".bak"));
        }
        finally
        {
            File.SetAttributes(_world.CatalogPath, FileAttributes.Normal);
        }
    }

    [Fact]
    [Trait("Behavior", "BHV-CATALOG-051")]
    public async Task A_catalog_held_open_gives_a_write_failure_keeps_its_bytes_and_leaves_no_temp()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("platform: file-lock an open handle blocks a replace only on Windows");
        }

        await _world.WriteAsync(_world.Standard("alpha"), Ct);
        var before = await _world.ReadAsync(Ct);

        // The real clock: the save waits a moment for the other program before it gives up.
        var session = await _world.Engine(clock: TimeProvider.System).Catalog.OpenAsync(_world.CatalogPath, Ct);

        CatalogSaveResult result;
        await using (new FileStream(_world.CatalogPath, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            result = await session.SaveAsync(WithGame(session, _world, "ember"), AddOf("ember"), Ct);
        }

        Assert.Equal(ErrorCode.CatalogWriteFailed, result.Error!.Code);
        Assert.Equal(before, await _world.ReadAsync(Ct));
        Assert.DoesNotContain(_world.CatalogFolderFiles(), name => name.EndsWith(".tmp", StringComparison.Ordinal));
    }
}
