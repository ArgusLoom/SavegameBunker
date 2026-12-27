using SavegameBunker.App.Infrastructure;

namespace SavegameBunker.App.Tests;

/// <summary>The start folder the real folder picker gets. The picker itself is a window of Windows and is not opened here.</summary>
public sealed class ShellPlatformTests
{
    [Theory]
    [InlineData("C:/Games/Saves", @"C:\Games\Saves")]
    [InlineData(@"C:\Games\..\Saves", @"C:\Saves")]
    [InlineData(@"C:\Games\Saves", @"C:\Games\Saves")]
    [InlineData("//server/share/Saves", @"\\server\share\Saves")]
    [InlineData(@"\\?\C:\Games", null)]
    [InlineData(@"\\.\C:\Games", null)]
    [InlineData(" ", null)]
    [InlineData(null, null)]
    [Trait("Behavior", "BHV-UI-319")]
    public void The_folder_picker_starts_at_a_full_path_with_backslashes(string? typed, string? expected) =>
        Assert.Equal(expected, ShellPlatform.PickerFolder(typed));
}
