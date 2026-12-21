using System.Globalization;
using System.Text;
using SavegameBunker.App.Formatting;
using SavegameBunker.App.Properties;
using SavegameBunker.App.ViewModels;
using SavegameBunker.Core.Backup;

namespace SavegameBunker.App.Tests.ViewModels;

/// <summary>
/// APP-05, UI-SPEC section 7: the status bar names the backup folder with its free space, says when it is not chosen or
/// its drive is gone, names the games list, and gives every full path as a tooltip. It probes nothing: the sweep hands it
/// what the root probe found.
/// </summary>
public sealed class StatusBarViewModelTests
{
    private static string Fmt(string template, params object[] arguments) =>
        string.Format(CultureInfo.CurrentCulture, CompositeFormat.Parse(template), arguments);

    private static string Win(string path) => path.Replace('/', Path.DirectorySeparatorChar);

    [Fact]
    [Trait("Behavior", "BHV-UI-135")]
    public void The_folder_is_shown_with_its_free_space_and_the_full_path_as_the_tooltip()
    {
        var bar = new StatusBarViewModel("C:/Games/games.json");

        bar.SetRoot(new RootInfo("E:/SaveBackups", BackupRootPresence.Available, 1_200_000_000_000));

        Assert.Equal(
            Fmt(Strings.StatusBar_FolderFree, Win("E:/SaveBackups"), SizeFormat.Describe(1_200_000_000_000, CultureInfo.CurrentCulture)),
            bar.FolderText);
        Assert.Equal(Win("E:/SaveBackups"), bar.FolderTooltip);
        Assert.False(bar.IsDriveMissing);
        Assert.Equal("HardDrive20", bar.DriveIconName);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-135")]
    public void A_folder_whose_free_space_is_not_known_is_shown_without_it()
    {
        var bar = new StatusBarViewModel("C:/Games/games.json");

        bar.SetRoot(new RootInfo("//nas/backups", BackupRootPresence.Available, null));

        Assert.Equal(Fmt(Strings.StatusBar_Folder, Win("//nas/backups")), bar.FolderText);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-135")]
    public void Before_the_first_backup_the_bar_says_the_folder_is_not_chosen_yet()
    {
        var bar = new StatusBarViewModel("C:/Games/games.json");

        Assert.Equal(Strings.StatusBar_NotChosen, bar.FolderText);

        bar.SetRoot(new RootInfo(null, BackupRootPresence.NotConfigured, null));

        Assert.Equal(Strings.StatusBar_NotChosen, bar.FolderText);
        Assert.Equal(string.Empty, bar.FolderTooltip);
        Assert.False(bar.IsDriveMissing);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-135")]
    public void A_drive_that_is_not_connected_turns_the_icon_and_the_words_red_and_keeps_the_path_as_the_tooltip()
    {
        var bar = new StatusBarViewModel("C:/Games/games.json");

        bar.SetRoot(new RootInfo("E:/SaveBackups", BackupRootPresence.VolumeOffline, null));

        Assert.Equal(Strings.StatusBar_FolderOffline, bar.FolderText);
        Assert.True(bar.IsDriveMissing);
        Assert.Equal("PlugDisconnected24", bar.DriveIconName);
        Assert.Equal(Win("E:/SaveBackups"), bar.FolderTooltip);

        bar.SetRoot(new RootInfo("E:/SaveBackups", BackupRootPresence.Available, 5));

        Assert.False(bar.IsDriveMissing);
        Assert.Equal("HardDrive20", bar.DriveIconName);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-135")]
    public void The_games_list_shows_its_file_name_and_its_full_path_as_the_tooltip()
    {
        var bar = new StatusBarViewModel("C:/Games/games.json");

        Assert.Equal(Fmt(Strings.StatusBar_GamesList, "games.json"), bar.GamesListText);
        Assert.Equal(Win("C:/Games/games.json"), bar.GamesListTooltip);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-135")]
    public void A_long_path_is_cut_at_the_front_so_the_end_that_tells_folders_apart_stays()
    {
        var bar = new StatusBarViewModel("C:/Games/games.json");
        string path = "E:/Backups/" + string.Join('/', Enumerable.Range(1, 12).Select(index => $"folder{index}")) + "/Final Save Backups";

        bar.SetRoot(new RootInfo(path, BackupRootPresence.Available, null));

        Assert.Contains("\u2026", bar.FolderText, StringComparison.Ordinal);
        Assert.Contains("Final Save Backups", bar.FolderText, StringComparison.Ordinal);
        Assert.DoesNotContain("E:", bar.FolderText, StringComparison.Ordinal);
        Assert.Equal(Win(path), bar.FolderTooltip);
    }
}
