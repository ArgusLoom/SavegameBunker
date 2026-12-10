// Restore swap spike: runs the Phase 5 swap mechanics against the real NTFS filesystem through the
// Phase 2 contract (PhysicalFileOperations) and prints what Windows actually does. Throwaway code.
using System.Diagnostics;
using System.IO.MemoryMappedFiles;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using SavegameBunker.Core.IO;

var ops = new PhysicalFileOperations(TimeProvider.System);
var root = Path.Combine(Path.GetTempPath(), "sbk-spike-" + Guid.NewGuid().ToString("N")[..8]);
Directory.CreateDirectory(root);
Console.WriteLine($"root: {root}  fs: {new DriveInfo(root).DriveFormat}");
var ct = CancellationToken.None;
int n = 0;

string NewSaveSet(string name)
{
    var d = Path.Combine(root, $"{++n:00}-{name}");
    Directory.CreateDirectory(Path.Combine(d, "sub"));
    File.WriteAllText(Path.Combine(d, "save.dat"), "OLD");
    File.WriteAllText(Path.Combine(d, "sub", "slot1.dat"), "OLD");
    return d;
}

string NewStaging(string live)
{
    var s = live + ".savegamebunker-restore-tmp-op1";
    Directory.CreateDirectory(s);
    File.WriteAllText(Path.Combine(s, "save.dat"), "NEW");
    return s;
}

async Task<string> Try(string label, Func<Task> action)
{
    var sw = Stopwatch.StartNew();
    try
    {
        await action();
        var r = $"OK ({sw.ElapsedMilliseconds} ms)";
        Console.WriteLine($"  {label}: {r}");
        return r;
    }
    catch (Exception ex)
    {
        var r = $"{ex.GetType().Name} 0x{ex.HResult:X8} after {sw.ElapsedMilliseconds} ms: {ex.Message.Split('\n')[0].Trim()}";
        Console.WriteLine($"  {label}: {r}");
        return r;
    }
}

void Mklink(string flag, string link, string target)
{
    var p = Process.Start(new ProcessStartInfo("cmd.exe", $"/c mklink {flag} \"{link}\" \"{target}\"")
    { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false })!;
    p.WaitForExit();
    if (p.ExitCode != 0) throw new IOException($"mklink {flag} failed: {p.StandardError.ReadToEnd().Trim()}");
}

string Content(string dir) => File.Exists(Path.Combine(dir, "save.dat")) ? File.ReadAllText(Path.Combine(dir, "save.dat")) : "<missing>";

async Task Swap(string live)
{
    var stage = NewStaging(live);
    var aside = live + ".savegamebunker-restore-old-op1";
    await ops.MoveDirectoryAsync(live, aside, ct);
    await ops.MoveDirectoryAsync(stage, live, ct);
    await ops.DeleteDirectoryAsync(aside, ct);
}

// E1 baseline: plain folder swap.
Console.WriteLine("E1 plain folder swap");
{
    var live = NewSaveSet("plain");
    await Try("swap", () => Swap(live));
    Console.WriteLine($"  live now: {Content(live)}; leftovers: {Directory.GetDirectories(root, "*savegamebunker-restore*").Length}");
}

// E2 save folder is a junction: v1 style (move at the link path) vs v2 style (swap at the final target).
foreach (var (flag, kind) in new[] { ("/J", "junction"), ("/D", "dir-symlink") })
{
    Console.WriteLine($"E2 save folder is a {kind}");
    var target = NewSaveSet(kind + "-target");
    var link = Path.Combine(root, $"{++n:00}-{kind}-link");
    try { Mklink(flag, link, target); }
    catch (Exception ex) { Console.WriteLine($"  SKIP: {ex.Message}"); continue; }

    var final = FinalPath(link);
    Console.WriteLine($"  final path of link: {final} (equals target: {string.Equals(final, target, StringComparison.OrdinalIgnoreCase)})");

    // v2: re-resolve, swap at the target, the link is never touched.
    await Try("v2 swap at target", () => Swap(final!));
    var li = new DirectoryInfo(link);
    Console.WriteLine($"  link still a link: {li.Attributes.HasFlag(FileAttributes.ReparsePoint)}; read through link: {Content(link)}; target: {Content(target)}");

    // v1 style for contrast: moving the link path moves the link itself.
    var v1Aside = link + ".v1-old";
    await Try("v1 move at link path", () => ops.MoveDirectoryAsync(link, v1Aside, ct));
    Console.WriteLine($"  after v1 move: aside is link: {new DirectoryInfo(v1Aside).Attributes.HasFlag(FileAttributes.ReparsePoint)}; target untouched: {Content(target)}");
}

// E3 a file in the live folder is held open, with the share modes a game or a tool typically uses.
foreach (var (share, label) in new[]
{
    (FileShare.None, "FileShare.None"),
    (FileShare.Read, "FileShare.Read"),
    (FileShare.ReadWrite, "FileShare.ReadWrite"),
    (FileShare.ReadWrite | FileShare.Delete, "FileShare.ReadWrite|Delete"),
})
{
    Console.WriteLine($"E3 open file in live folder ({label})");
    var live = NewSaveSet("open-" + label.Replace('|', '-').Replace("FileShare.", ""));
    var aside = live + ".savegamebunker-restore-old-op1";
    using (new FileStream(Path.Combine(live, "sub", "slot1.dat"), FileMode.Open, FileAccess.ReadWrite, share))
    {
        await Try("move aside", () => ops.MoveDirectoryAsync(live, aside, ct));
    }
}

// E4 the folder itself is held: a process whose working directory is the save folder (a terminal), and a watcher.
{
    Console.WriteLine("E4 process with its working directory in the live folder");
    var live = NewSaveSet("cwd");
    var p = Process.Start(new ProcessStartInfo("cmd.exe", "/c ping -n 6 127.0.0.1 >nul") { WorkingDirectory = live, UseShellExecute = false, CreateNoWindow = true })!;
    Thread.Sleep(300);
    await Try("move aside", () => ops.MoveDirectoryAsync(live, live + ".savegamebunker-restore-old-op1", ct));
    p.Kill(entireProcessTree: true); p.WaitForExit();

    Console.WriteLine("E4b FileSystemWatcher on the live folder (sync clients, launchers)");
    var live2 = NewSaveSet("watched");
    using (var w = new FileSystemWatcher(live2) { IncludeSubdirectories = true, EnableRaisingEvents = true })
    {
        await Try("move aside", () => ops.MoveDirectoryAsync(live2, live2 + ".savegamebunker-restore-old-op1", ct));
    }

    Console.WriteLine("E4c memory-mapped save file in the live folder");
    var live3 = NewSaveSet("mapped");
    using (var mmf = MemoryMappedFile.CreateFromFile(Path.Combine(live3, "save.dat"), FileMode.Open, null, 0, MemoryMappedFileAccess.Read))
    using (var view = mmf.CreateViewAccessor(0, 0, MemoryMappedFileAccess.Read))
    {
        await Try("move aside", () => ops.MoveDirectoryAsync(live3, live3 + ".savegamebunker-restore-old-op1", ct));
    }
}

// E5 the game recreates the save folder between move-aside and move-in.
{
    Console.WriteLine("E5 live folder recreated mid-swap");
    var live = NewSaveSet("recreated");
    var stage = NewStaging(live);
    var aside = live + ".savegamebunker-restore-old-op1";
    await Try("move aside", () => ops.MoveDirectoryAsync(live, aside, ct));
    Directory.CreateDirectory(live);
    File.WriteAllText(Path.Combine(live, "autosave.dat"), "GAME");
    await Try("move in", () => ops.MoveDirectoryAsync(stage, live, ct));
    Console.WriteLine($"  state: live={Directory.Exists(live)} old={Directory.Exists(aside)} new={Directory.Exists(stage)} (the 'live + old + new' row)");
}

// E6 deleting the aside folder: read-only files and folders, a junction inside pointing at other data, an open file.
{
    Console.WriteLine("E6 delete aside folder");
    var other = NewSaveSet("other-data");
    var aside = NewSaveSet("aside");
    File.SetAttributes(Path.Combine(aside, "save.dat"), FileAttributes.ReadOnly);
    new DirectoryInfo(Path.Combine(aside, "sub")).Attributes |= FileAttributes.ReadOnly;
    File.SetAttributes(Path.Combine(aside, "sub", "slot1.dat"), FileAttributes.ReadOnly | FileAttributes.Hidden);
    Mklink("/J", Path.Combine(aside, "link-to-other"), other);
    await Try("delete (read-only + inner junction)", () => ops.DeleteDirectoryAsync(aside, ct));
    Console.WriteLine($"  aside gone: {!Directory.Exists(aside)}; other data intact: {Content(other)} / {File.Exists(Path.Combine(other, "sub", "slot1.dat"))}");

    var aside2 = NewSaveSet("aside-open");
    using (new FileStream(Path.Combine(aside2, "save.dat"), FileMode.Open, FileAccess.Read, FileShare.Read))
    {
        await Try("delete with a file held open", () => ops.DeleteDirectoryAsync(aside2, ct));
    }
    Console.WriteLine($"  after a failed delete: folder exists={Directory.Exists(aside2)}, save.dat exists={File.Exists(Path.Combine(aside2, "save.dat"))}, sub exists={Directory.Exists(Path.Combine(aside2, "sub"))}");
}

// E6c a failed delete part-way through: does it leave a half-deleted aside folder?
{
    Console.WriteLine("E6c delete fails on a file that comes later in the walk");
    var aside3 = NewSaveSet("aside-partial");
    using (new FileStream(Path.Combine(aside3, "sub", "slot1.dat"), FileMode.Open, FileAccess.Read, FileShare.Read))
    {
        await Try("delete", () => ops.DeleteDirectoryAsync(aside3, ct));
    }
    Console.WriteLine($"  after the failed delete: save.dat exists={File.Exists(Path.Combine(aside3, "save.dat"))}, sub/slot1.dat exists={File.Exists(Path.Combine(aside3, "sub", "slot1.dat"))}");
}

// E3b a transient lock (an antivirus scan) released 300 ms after the move-aside starts.
{
    Console.WriteLine("E3b transient lock released after 300 ms");
    var live = NewSaveSet("transient");
    var fs = new FileStream(Path.Combine(live, "save.dat"), FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
    _ = Task.Delay(300).ContinueWith(_ => fs.Dispose());
    await Try("move aside", () => ops.MoveDirectoryAsync(live, live + ".savegamebunker-restore-old-op1", ct));
    await Task.Delay(400);
}

// E7 journal write: durability call cost.
{
    Console.WriteLine("E7 journal written durably");
    var j = Path.Combine(root, "journal.json");
    await Try("WriteDurableAsync 2 KB", () => ops.WriteDurableAsync(j, new byte[2048], ct));
}

// Cleanup: the spike's own temp root, through the same never-follow-links delete.
await ops.DeleteDirectoryAsync(root, ct);
Console.WriteLine($"cleanup: root gone {!Directory.Exists(root)}");

static string? FinalPath(string path)
{
    using SafeFileHandle h = CreateFileW(path, 0, 7, IntPtr.Zero, 3, 0x02000000, IntPtr.Zero);
    if (h.IsInvalid) return null;
    var buf = new char[1024];
    uint len = GetFinalPathNameByHandleW(h, buf, (uint)buf.Length, 0);
    var s = new string(buf, 0, (int)len);
    return s.StartsWith(@"\\?\UNC\", StringComparison.Ordinal) ? @"\\" + s[8..] : s.StartsWith(@"\\?\", StringComparison.Ordinal) ? s[4..] : s;
}

[DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
static extern SafeFileHandle CreateFileW(string name, uint access, uint share, IntPtr sa, uint disposition, uint flags, IntPtr template);

[DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
static extern uint GetFinalPathNameByHandleW(SafeFileHandle h, char[] buf, uint len, uint flags);
