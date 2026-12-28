using System.Reflection;
using SavegameBunker.Core.Catalog;
using SavegameBunker.Core.IO;
using SavegameBunker.Core.Outcomes;
using SavegameBunker.Core.Tests.Faults;

namespace SavegameBunker.Core.Tests.Catalog;

/// <summary>
/// The first save of an existing catalog under a fault at every counted file call (D-04, D-05): the
/// catalog and its safety copy are each either complete or absent, and the safety copy always comes first.
/// </summary>
public sealed class CatalogFaultTests : IDisposable
{
    private readonly CatalogWorld _world = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public void Dispose() => _world.Dispose();

    /// <summary>Puts the catalog folder back to one hand-edited catalog; synchronous because the harness asks for a fault plan synchronously.</summary>
    private byte[] Reset()
    {
        foreach (var file in Directory.EnumerateFiles(_world.CatalogDirectory))
        {
            File.Delete(file);
        }

        File.WriteAllText(_world.CatalogPath, _world.Standard("alpha"));
        return File.ReadAllBytes(_world.CatalogPath);
    }

    /// <summary>Opens the catalog and saves one added game through <paramref name="files"/>; the result is null when the process died.</summary>
    private async Task<CatalogSaveResult> FirstSaveAsync(IFileOperations files, CancellationToken saveToken = default)
    {
        var session = await _world.Engine(files).Catalog.OpenAsync(_world.CatalogPath, Ct);
        var data = new CatalogData(
            session.Current.Data.BackupRootTemplate,
            [.. session.Current.Data.Games, new CatalogGame("ember", "ember", CatalogWorld.Slash(_world.SaveFolder("ember")))]);
        return await session.SaveAsync(data, new CatalogEdit(CatalogEditKind.AddGame, "ember", 1), saveToken == default ? Ct : saveToken);
    }

    /// <summary>The counted calls of an unfaulted first save, and the bytes it leaves.</summary>
    private async Task<(IReadOnlyList<CallLogEntry> Calls, byte[] NewBytes)> DryRunAsync()
    {
        Reset();
        var wrapper = new FaultInjectingFileOperations(new PhysicalFileOperations(TimeProvider.System), FaultPlan.None);
        var result = await FirstSaveAsync(wrapper);
        Assert.True(result.IsSaved);
        return (wrapper.CallLog, await _world.ReadAsync(Ct));
    }

    [Fact]
    [Trait("Behavior", "BHV-CATALOG-052")]
    public async Task A_failure_at_any_safety_copy_call_refuses_the_save_and_keeps_the_catalog_identical()
    {
        var (calls, _) = await DryRunAsync();
        var safetyCopyCalls = calls.Where(c => c.Paths.Any(p => p.Contains(".bak", StringComparison.Ordinal))).Select(c => c.Index).ToHashSet();
        Assert.NotEmpty(safetyCopyCalls);
        Assert.True(safetyCopyCalls.Max() < calls.Max(c => c.Index), "the safety copy must come before the catalog write");

        byte[] original = [];
        CatalogSaveResult? result = null;
        var real = new PhysicalFileOperations(TimeProvider.System);

        var total = await FaultHarness.ForEachCallIndexAsync(
            planFor: n =>
            {
                original = Reset();
                result = null;
                return FaultPlan.FailBefore(n);
            },
            runOnce: async wrapper => result = await FirstSaveAsync(wrapper),
            assertAfter: async (n, wrapper) =>
            {
                if (!wrapper.Triggered)
                {
                    Assert.True(result!.IsSaved);
                    return;
                }

                Assert.False(result!.IsSaved);
                if (safetyCopyCalls.Contains(n))
                {
                    Assert.Equal(ErrorCode.CatalogSafetyCopyFailed, result.Error!.Code);
                    Assert.Equal(original, await _world.ReadAsync(Ct));
                }
                else
                {
                    Assert.Equal(ErrorCode.CatalogWriteFailed, result.Error!.Code);
                    Assert.Equal(original, await _world.ReadAsync(Ct));
                }
            },
            real,
            maxCalls: 20);

        Assert.Equal(calls.Count, total);
    }

    [Fact]
    [Trait("Behavior", "BHV-CATALOG-053")]
    public async Task A_crash_after_any_call_leaves_the_complete_old_or_new_catalog_and_the_safety_copy_first()
    {
        var (calls, newBytes) = await DryRunAsync();
        byte[] original = [];
        var real = new PhysicalFileOperations(TimeProvider.System);
        var bak = _world.CatalogPath + ".bak";

        var total = await FaultHarness.ForEachCallIndexAsync(
            planFor: n =>
            {
                original = Reset();
                return FaultPlan.CrashAfter(n);
            },
            runOnce: async wrapper => await FirstSaveAsync(wrapper),
            assertAfter: async (n, wrapper) =>
            {
                var catalog = await _world.ReadAsync(Ct);
                var isOld = catalog.AsSpan().SequenceEqual(original);
                var isNew = catalog.AsSpan().SequenceEqual(newBytes);
                Assert.True(isOld || isNew, $"after a crash at call {n} the catalog is neither the old nor the new bytes");

                if (File.Exists(bak))
                {
                    Assert.Equal(original, await File.ReadAllBytesAsync(bak, Ct));
                }

                if (isNew)
                {
                    // A new catalog without the complete original beside it would be the lost hand edit D-05 forbids.
                    Assert.True(File.Exists(bak), $"after a crash at call {n} the new catalog has no safety copy");
                    Assert.Equal(original, await File.ReadAllBytesAsync(bak, Ct));
                }
            },
            real,
            maxCalls: 20);

        Assert.Equal(calls.Count, total);
    }

    [Fact]
    [Trait("Behavior", "BHV-CATALOG-069")]
    public async Task A_replace_that_cost_the_games_list_leaves_the_new_list_in_its_hidden_file()
    {
        var (_, newBytes) = await DryRunAsync();
        Reset();
        var files = DispatchProxy.Create<IFileOperations, LosingFiles>();
        ((LosingFiles)(object)files).Lost = _world.CatalogPath;

        var result = await FirstSaveAsync(files, Ct);

        Assert.Equal(ErrorCode.CatalogWriteFailed, result.Error!.Code);
        Assert.False(File.Exists(_world.CatalogPath));
        var left = Assert.Single(Directory.EnumerateFiles(_world.CatalogDirectory, "*", new EnumerationOptions { AttributesToSkip = 0 }), path => !path.EndsWith(".bak", StringComparison.Ordinal));
        Assert.Equal(newBytes, await File.ReadAllBytesAsync(left, Ct));
    }

    [Fact]
    [Trait("Behavior", "BHV-CATALOG-062")]
    public async Task A_cancel_after_the_catalog_is_replaced_still_saves_and_the_next_save_is_not_refused()
    {
        var (calls, newBytes) = await DryRunAsync();
        var last = calls[^1];
        Assert.Equal(nameof(IFileOperations.ReplaceFileAsync), last.Member);
        Assert.Contains(last.Paths, p => p.EndsWith("games.json", StringComparison.Ordinal));
        Reset();
        using var cts = new CancellationTokenSource();
        var wrapper = new FaultInjectingFileOperations(new PhysicalFileOperations(TimeProvider.System), FaultPlan.CancelAfter(last.Index, cts));
        var session = await _world.Engine(wrapper).Catalog.OpenAsync(_world.CatalogPath, Ct);
        var data = new CatalogData(
            session.Current.Data.BackupRootTemplate,
            [.. session.Current.Data.Games, new CatalogGame("ember", "ember", CatalogWorld.Slash(_world.SaveFolder("ember")))]);

        var result = await session.SaveAsync(data, new CatalogEdit(CatalogEditKind.AddGame, "ember", 1), cts.Token);

        Assert.True(wrapper.Triggered);
        Assert.True(result.IsSaved);
        Assert.Equal(newBytes, await _world.ReadAsync(Ct));
        var more = new CatalogData(
            data.BackupRootTemplate,
            [.. data.Games, new CatalogGame("cinder", "cinder", CatalogWorld.Slash(_world.SaveFolder("cinder")))]);
        Assert.True((await session.SaveAsync(more, edit: null, Ct)).IsSaved);
    }

    [Fact]
    [Trait("Behavior", "BHV-CATALOG-063")]
    public async Task A_cancel_before_the_catalog_is_replaced_leaves_the_old_catalog_and_no_temp_file()
    {
        var (calls, _) = await DryRunAsync();
        var real = new PhysicalFileOperations(TimeProvider.System);

        for (var n = 1; n < calls.Count; n++)
        {
            var original = Reset();
            using var cts = new CancellationTokenSource();
            var wrapper = new FaultInjectingFileOperations(real, FaultPlan.CancelAfter(n, cts));

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => FirstSaveAsync(wrapper, cts.Token));

            Assert.True(wrapper.Triggered);
            Assert.DoesNotContain(_world.CatalogFolderFiles(), name => name.EndsWith(".tmp", StringComparison.Ordinal));
            Assert.Equal(original, await _world.ReadAsync(Ct));
        }
    }
}

// The real file operations, but the replace of one file removes it and then fails, as Windows can.
#pragma warning disable CA1812, CA1852 // DispatchProxy makes the instances and derives from this class at run time.
internal class LosingFiles : DispatchProxy
#pragma warning restore CA1812, CA1852
{
    private readonly PhysicalFileOperations _real = new(TimeProvider.System);

    public string Lost { get; set; } = string.Empty;

    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
    {
        if (targetMethod!.Name == nameof(IFileOperations.ReplaceFileAsync) && (string)args![1]! == Lost)
        {
            File.Delete(Lost);
            return Task.FromException(new IOException("The replacement file could not be renamed."));
        }

        return targetMethod.Invoke(_real, args);
    }
}
