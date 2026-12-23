using SavegameBunker.App.ViewModels;

namespace SavegameBunker.App.Tests.ViewModels;

/// <summary>APP-13, T-08-10: only a payload that is one existing folder names a save folder, as in v1.</summary>
public sealed class DropFolderTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("sgb-drop-").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    [Trait("Behavior", "BHV-UI-268")]
    public void One_existing_folder_is_accepted_with_its_path()
    {
        string folder = Directory.CreateDirectory(Path.Combine(_root, "Saves")).FullName;

        Assert.True(DropFolder.TrySingleExistingDirectory([folder], out string directory));
        Assert.Equal(folder, directory);
    }

    [Theory]
    [InlineData("no payload")]
    [InlineData("no item")]
    [InlineData("two folders")]
    [InlineData("an empty path")]
    [InlineData("a blank path")]
    [InlineData("a file")]
    [InlineData("a shortcut")]
    [InlineData("a missing folder")]
    [InlineData("a path that is no path")]
    [Trait("Behavior", "BHV-UI-268")]
    public void Anything_but_one_existing_folder_is_refused(string payload)
    {
        string folder = Directory.CreateDirectory(Path.Combine(_root, "Saves")).FullName;
        string file = Path.Combine(_root, "slot1.sav");
        string shortcut = Path.Combine(_root, "Saves.lnk");
        File.WriteAllText(file, "x");
        File.WriteAllText(shortcut, "x");
        string[]? paths = payload switch
        {
            "no payload" => null,
            "no item" => [],
            "two folders" => [folder, _root],
            "an empty path" => [string.Empty],
            "a blank path" => ["   "],
            "a file" => [file],
            "a shortcut" => [shortcut],
            "a missing folder" => [Path.Combine(_root, "missing")],
            "a path that is no path" => [folder + "\0"],
            _ => throw new ArgumentOutOfRangeException(nameof(payload), payload, null),
        };

        Assert.False(DropFolder.TrySingleExistingDirectory(paths, out string directory));
        Assert.Equal(string.Empty, directory);
    }
}
