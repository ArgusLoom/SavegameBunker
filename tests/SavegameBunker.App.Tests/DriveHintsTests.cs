using System.IO;
using SavegameBunker.App.Platform;
using SavegameBunker.App.ViewModels;

namespace SavegameBunker.App.Tests;

/// <summary>
/// Pins <see cref="DriveHints.ChooseStartFolder"/>'s selection matrix,
/// <see cref="DriveHints.ShouldProbeReadiness"/>'s DriveType gate and
/// <see cref="DriveHints.SuggestBackupStartFolder"/>'s never-throw contract on the real machine.
/// </summary>
public sealed class DriveHintsTests
{
    private const string SystemRoot = @"C:\";

    /// <summary>
    /// <see cref="DriveInfo.IsReady"/> on a stale mapped network drive blocks for the SMB timeout
    /// and is slow on optical drives, and only Fixed and Removable volumes can ever be chosen by
    /// <see cref="DriveHints.ChooseStartFolder"/> — so the readiness probe is skipped for every
    /// other drive type.
    /// </summary>
    [Theory]
    [InlineData(DriveType.Fixed, true)]
    [InlineData(DriveType.Removable, true)]
    [InlineData(DriveType.Network, false)]
    [InlineData(DriveType.CDRom, false)]
    [InlineData(DriveType.Ram, false)]
    [InlineData(DriveType.NoRootDirectory, false)]
    [InlineData(DriveType.Unknown, false)]
    public void Readiness_is_probed_only_for_fixed_and_removable_drives(DriveType type, bool expected)
    {
        Assert.Equal(expected, DriveHints.ShouldProbeReadiness(type));
    }

    [Fact]
    public void No_qualifying_volume_yields_null()
    {
        var result = DriveHints.ChooseStartFolder(
            [], SystemRoot);

        Assert.Null(result);
    }

    [Fact]
    public void A_single_ready_removable_volume_is_chosen()
    {
        var result = DriveHints.ChooseStartFolder(
            [(@"F:\", DriveType.Removable, true)], SystemRoot);

        Assert.Equal(@"F:\", result);
    }

    [Fact]
    public void The_system_volume_is_never_chosen()
    {
        var result = DriveHints.ChooseStartFolder(
            [(@"C:\", DriveType.Fixed, true)], SystemRoot);

        Assert.Null(result);
    }

    [Fact]
    public void A_non_system_fixed_volume_is_chosen_because_external_SSDs_report_as_fixed()
    {
        var result = DriveHints.ChooseStartFolder(
            [(@"C:\", DriveType.Fixed, true), (@"E:\", DriveType.Fixed, true)], SystemRoot);

        Assert.Equal(@"E:\", result);
    }

    [Fact]
    public void Removable_wins_over_a_non_system_fixed_volume()
    {
        var result = DriveHints.ChooseStartFolder(
            [(@"E:\", DriveType.Fixed, true), (@"F:\", DriveType.Removable, true)], SystemRoot);

        Assert.Equal(@"F:\", result);
    }

    [Fact]
    public void A_volume_that_is_not_ready_is_skipped()
    {
        var result = DriveHints.ChooseStartFolder(
            [(@"F:\", DriveType.Removable, false), (@"E:\", DriveType.Fixed, true)], SystemRoot);

        Assert.Equal(@"E:\", result);
    }

    [Fact]
    public void A_network_volume_is_never_chosen()
    {
        var result = DriveHints.ChooseStartFolder(
            [(@"Z:\", DriveType.Network, true)], SystemRoot);

        Assert.Null(result);
    }

    [Fact]
    public void Several_removable_volumes_resolve_to_the_lowest_root()
    {
        var result = DriveHints.ChooseStartFolder(
            [(@"G:\", DriveType.Removable, true), (@"F:\", DriveType.Removable, true)], SystemRoot);

        Assert.Equal(@"F:\", result);
    }

    [Fact]
    public void The_system_root_comparison_ignores_drive_letter_case()
    {
        var result = DriveHints.ChooseStartFolder(
            [(@"c:\", DriveType.Fixed, true)], SystemRoot);

        Assert.Null(result);
    }

    [Fact]
    public void Enumerating_the_real_machine_never_throws_and_never_returns_the_system_volume()
    {
        var result = DriveHints.SuggestBackupStartFolder();

        if (result is not null)
        {
            Assert.True(Path.IsPathRooted(result));
            Assert.True(Directory.Exists(result));
            Assert.NotEqual(
                Path.GetPathRoot(Environment.GetFolderPath(Environment.SpecialFolder.Windows)),
                result,
                StringComparer.OrdinalIgnoreCase);
        }
    }

    /// <summary>
    /// The first-backup dialog names the kind of drive in its status line. The word is display only: nothing refuses, redirects or
    /// ranks a folder by it (SPEC, Backup destination), so a type without a word is simply left out.
    /// </summary>
    [Theory]
    [InlineData(DriveType.Fixed, "Fixed")]
    [InlineData(DriveType.Removable, "Removable")]
    [InlineData(DriveType.Network, "Network")]
    [InlineData(DriveType.CDRom, "Unknown")]
    [InlineData(DriveType.Ram, "Unknown")]
    [InlineData(DriveType.NoRootDirectory, "Unknown")]
    [InlineData(DriveType.Unknown, "Unknown")]
    public void A_drive_type_becomes_the_word_kind_the_status_line_shows(DriveType type, string expected)
    {
        Assert.Equal(Enum.Parse<DriveKind>(expected), DriveHints.KindOf(type));
    }

    [Theory]
    [InlineData(@"\\nas\backups\games", @"\\nas\backups")]
    [InlineData("//nas/backups/games", @"\\nas\backups")]
    public void A_share_is_a_network_drive_whose_root_is_the_share_and_nothing_connects_to_it(string folder, string root)
    {
        DriveFacts? facts = DriveHints.Inspect(folder);

        Assert.Equal(new DriveFacts(root, DriveKind.Network), facts);
    }

    [Fact]
    public void A_local_folder_has_its_drive_letter_as_the_root_without_a_trailing_separator_and_text_that_is_no_path_has_none()
    {
        string temp = Path.GetTempPath();
        DriveFacts? facts = DriveHints.Inspect(Path.Combine(temp, "not there yet"));

        Assert.NotNull(facts);
        Assert.Equal(Path.GetPathRoot(temp)!.TrimEnd('\\', '/'), facts.Root, StringComparer.OrdinalIgnoreCase);
        Assert.NotEqual(DriveKind.Network, facts.Kind);
        Assert.Null(DriveHints.Inspect("relative/folder"));
        Assert.Null(DriveHints.Inspect("   "));
        Assert.Null(DriveHints.Inspect("\0:<>"));
    }
}
