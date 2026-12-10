using System.IO;
using SavegameBunker.App.Infrastructure;
using SavegameBunker.Core.Paths;

namespace SavegameBunker.App.Tests;

/// <summary>
/// The values the App hands to Core (ARCH-07): the machine's real folders, and an unresolvable
/// Documents or Saved Games folder reaches Core as null, never as an empty string.
/// </summary>
public sealed class KnownFoldersTests
{
    [Fact]
    public void AppData_LocalAppData_and_UserProfile_are_the_absolute_environment_folders()
    {
        KnownFolderValues values = KnownFolders.Read();

        Assert.Equal(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), values.AppData);
        Assert.Equal(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), values.LocalAppData);
        Assert.Equal(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), values.UserProfile);
        Assert.True(Path.IsPathRooted(values.AppData));
        Assert.True(Path.IsPathRooted(values.LocalAppData));
        Assert.True(Path.IsPathRooted(values.UserProfile));
    }

    [Fact]
    public void Documents_is_MyDocuments_or_null_when_that_is_empty_and_never_an_empty_string()
    {
        string myDocuments = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);

        string? documents = KnownFolders.Read().Documents;

        Assert.Equal(myDocuments.Length == 0 ? null : myDocuments, documents);
    }

    [Fact]
    public void SavedGames_is_null_or_an_absolute_path_and_never_an_empty_string()
    {
        // SHGetKnownFolderPath without flags returns the folder's path whether or not the directory
        // exists, so a fresh profile or a CI image may name a missing folder; existence is not asserted.
        string? savedGames = KnownFolders.Read().SavedGames;

        if (savedGames is null)
            return;

        Assert.NotEmpty(savedGames);
        Assert.True(Path.IsPathRooted(savedGames), savedGames);
    }
}
