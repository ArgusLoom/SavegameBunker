using System.Diagnostics;
using SavegameBunker.Core.IO;

namespace SavegameBunker.Core.Tests.IO;

/// <summary>
/// <see cref="ReparseRules"/> (ARCH-07): a symbolic link or junction is a link, everything else,
/// including a reparse-flagged entry with no link target such as a cloud placeholder, is content.
/// Link creation needs a privilege or a platform; a case that cannot create its link skips with a
/// <c>platform:</c> reason instead of passing vacuously.
/// </summary>
public sealed class ReparseRulesTests : IDisposable
{
    private readonly TempFolder _temp = new();

    public void Dispose() => _temp.Dispose();

    [Fact]
    public void A_plain_file_and_a_plain_folder_are_not_links()
    {
        string file = _temp.Combine("plain.txt");
        File.WriteAllText(file, "x");
        string folder = _temp.Combine("plain");
        Directory.CreateDirectory(folder);

        Assert.False(ReparseRules.IsFileLink(file, File.GetAttributes(file)));
        Assert.False(ReparseRules.IsDirectoryLink(folder, File.GetAttributes(folder)));
    }

    [Fact]
    public void A_file_symlink_is_a_file_link()
    {
        string target = _temp.Combine("target.txt");
        File.WriteAllText(target, "x");
        string link = _temp.Combine("link.txt");
        CreateSymlinkOrSkip(() => File.CreateSymbolicLink(link, target));

        Assert.True(ReparseRules.IsFileLink(link, File.GetAttributes(link)));
    }

    [Fact]
    public void A_directory_symlink_is_a_directory_link()
    {
        string target = _temp.Combine("target");
        Directory.CreateDirectory(target);
        string link = _temp.Combine("link");
        CreateSymlinkOrSkip(() => Directory.CreateSymbolicLink(link, target));

        Assert.True(ReparseRules.IsDirectoryLink(link, File.GetAttributes(link)));
    }

    [Fact]
    public void A_junction_is_a_directory_link_on_windows()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("platform: junction NTFS junctions exist only on Windows");
        }

        string target = _temp.Combine("target");
        Directory.CreateDirectory(target);
        string link = _temp.Combine("junction");
        string reason = CreateJunction(link, target);
        if (reason.Length > 0)
        {
            Assert.Skip("platform: junction " + reason);
        }

        Assert.True(ReparseRules.IsDirectoryLink(link, File.GetAttributes(link)));
    }

    [Fact]
    public void A_reparse_flag_without_a_link_target_stays_content()
    {
        // The shape of a OneDrive Files On-Demand placeholder: flagged as a reparse point, but the
        // entry has no link target. Passing the flag for a plain file and folder stands in for it.
        string file = _temp.Combine("placeholder.txt");
        File.WriteAllText(file, "x");
        string folder = _temp.Combine("placeholder");
        Directory.CreateDirectory(folder);

        Assert.False(ReparseRules.IsFileLink(file, FileAttributes.ReparsePoint));
        Assert.False(ReparseRules.IsDirectoryLink(folder, FileAttributes.ReparsePoint));
    }

    [Fact]
    public void Without_the_reparse_flag_a_path_is_never_a_link_even_when_it_is_one()
    {
        string fileTarget = _temp.Combine("target.txt");
        File.WriteAllText(fileTarget, "x");
        string fileLink = _temp.Combine("link.txt");
        CreateSymlinkOrSkip(() => File.CreateSymbolicLink(fileLink, fileTarget));
        string folderTarget = _temp.Combine("target");
        Directory.CreateDirectory(folderTarget);
        string folderLink = _temp.Combine("link");
        CreateSymlinkOrSkip(() => Directory.CreateSymbolicLink(folderLink, folderTarget));

        // The attribute gate comes first, as in v1: the caller's attribute set decides.
        Assert.False(ReparseRules.IsFileLink(fileLink, FileAttributes.Normal));
        Assert.False(ReparseRules.IsDirectoryLink(folderLink, FileAttributes.Directory));
    }

    private static void CreateSymlinkOrSkip(Action create)
    {
        try
        {
            create();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Assert.Skip("platform: symlink could not be created (" + ex.GetType().Name + ")");
        }
    }

    private static string CreateJunction(string link, string target)
    {
        ProcessStartInfo start = new("cmd.exe")
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };
        start.ArgumentList.Add("/c");
        start.ArgumentList.Add("mklink");
        start.ArgumentList.Add("/J");
        start.ArgumentList.Add(link);
        start.ArgumentList.Add(target);

        using Process? process = Process.Start(start);
        if (process is null)
        {
            return "could not be created (cmd.exe did not start)";
        }

        process.StandardOutput.ReadToEnd();
        process.StandardError.ReadToEnd();
        process.WaitForExit();
        return process.ExitCode == 0 && Directory.Exists(link) ? string.Empty : "could not be created (mklink failed)";
    }
}
