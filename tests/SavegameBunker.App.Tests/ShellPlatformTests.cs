using System.Diagnostics;
using System.IO;
using SavegameBunker.App.Infrastructure;
using SavegameBunker.App.ViewModels;

namespace SavegameBunker.App.Tests;

/// <summary>What the real platform hands to Windows. No picker, no Explorer and no other program is opened here.</summary>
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

    // Without the separator Windows runs "witcher3.bat" when it is asked to open "witcher3" (seen on Windows 11, 2026-12-29).
    [Fact]
    [Trait("Behavior", "BHV-UI-334")]
    public void A_folder_is_opened_as_a_folder_also_when_a_program_of_its_name_lies_beside_it()
    {
        string root = Directory.CreateTempSubdirectory("sgb-shell-").FullName;
        try
        {
            string folder = Directory.CreateDirectory(Path.Combine(root, "witcher3")).FullName;
            File.WriteAllText(folder + ".bat", "exit");
            List<ProcessStartInfo> started = [];
            ShellPlatform platform = Recording(started);

            platform.OpenFolder(folder);
            platform.OpenFolder(folder + @"\");
            platform.OpenInEditor(folder);

            Assert.Equal([folder + @"\", folder + @"\", folder + @"\"], started.Select(info => info.FileName));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-335")]
    public void Explorer_is_started_by_its_full_path()
    {
        string file = Path.GetTempFileName();
        try
        {
            List<ProcessStartInfo> started = [];

            Assert.Equal(OpenOutcome.OpenedInExplorer, Recording(started).OpenInEditor(file).Outcome);

            ProcessStartInfo info = Assert.Single(started);
            Assert.True(Path.IsPathFullyQualified(info.FileName) && File.Exists(info.FileName), info.FileName);
            Assert.Equal(["/select,", file], info.ArgumentList);
        }
        finally
        {
            File.Delete(file);
        }
    }

    private static ShellPlatform Recording(List<ProcessStartInfo> started) => new(info =>
    {
        started.Add(info);
        return new OpenResult(OpenOutcome.Opened);
    });
}
