using SavegameBunker.Core.Restore;
using SavegameBunker.Core.Tests.Backup;

namespace SavegameBunker.Core.Tests.Restore;

/// <summary>
/// <see cref="FolderObserver"/> is the one presence rule (RST-07). A directory is present, including through a directory
/// symlink; access denied, a file at the path and a missing parent are unknown, never absent.
/// </summary>
public sealed class FolderObserverTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "sbk-observe-" + Guid.NewGuid().ToString("N"));

    public FolderObserverTests() => Directory.CreateDirectory(_root);

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-099")]
    public void A_folder_is_present()
    {
        string folder = Path.Combine(_root, "saves");
        Directory.CreateDirectory(folder);

        Assert.Equal(FolderPresence.Present, FolderObserver.Observe(folder));
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-099")]
    public void A_directory_symlink_to_a_folder_is_present()
    {
        string target = Path.Combine(_root, "real");
        string link = Path.Combine(_root, "link");
        Directory.CreateDirectory(target);
        try
        {
            Directory.CreateSymbolicLink(link, target);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Assert.Skip("platform: symlink could not be created (" + ex.GetType().Name + ")");
        }

        Assert.Equal(FolderPresence.Present, FolderObserver.Observe(link));
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-099")]
    public void A_missing_child_of_an_existing_folder_is_absent()
    {
        Assert.Equal(FolderPresence.Absent, FolderObserver.Observe(Path.Combine(_root, "missing")));
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-099")]
    public void A_file_at_the_path_is_unknown()
    {
        string file = Path.Combine(_root, "slot.dat");
        File.WriteAllText(file, "x");

        Assert.Equal(FolderPresence.Unknown, FolderObserver.Observe(file));
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-099")]
    public void A_child_of_a_missing_parent_is_unknown()
    {
        Assert.Equal(FolderPresence.Unknown, FolderObserver.Observe(Path.Combine(_root, "gone", "saves")));
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-099")]
    public void A_child_of_a_folder_with_a_deny_list_ace_is_unknown()
    {
        string parent = Path.Combine(_root, "denied");
        Directory.CreateDirectory(parent);
        string child = Path.Combine(parent, "saves");
        Directory.CreateDirectory(child);
        using IDisposable _ = SnapshotWalkerTests.DenyRead(parent);

        Assert.Equal(FolderPresence.Unknown, FolderObserver.Observe(child));
    }
}
