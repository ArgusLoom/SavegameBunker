// Catalog spike (Phase 3, Step 0): runs the shipped WindowsPathCanonicalizer against real Windows path
// spellings and probes the single-instance mutex. Throwaway code; prints what Windows actually does.
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Security.Principal;
using System.Text;
using SavegameBunker.Core.Paths;

static string Sanitize(string s)
{
    string profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    if (profile.Length > 0)
        s = s.Replace(profile, "%USERPROFILE%", StringComparison.OrdinalIgnoreCase);
    string temp = Path.GetTempPath().TrimEnd('\\');
    s = s.Replace(temp, "%TEMP%", StringComparison.OrdinalIgnoreCase);
    s = s.Replace(Environment.MachineName, "<machine>", StringComparison.OrdinalIgnoreCase);
    s = s.Replace(@"\Users\" + Environment.UserName, @"\Users\<user>", StringComparison.OrdinalIgnoreCase);
    s = System.Text.RegularExpressions.Regex.Replace(s, @"Volume\{[0-9a-fA-F-]{36}\}", "Volume{<guid>}");
    s = System.Text.RegularExpressions.Regex.Replace(s, @"S-1-5-21-[\d-]+", "S-1-5-21-<redacted>");
    return s;
}

static void Say(string s) => Console.WriteLine(Sanitize(s));

if (args.Contains("--child"))
{
    RunChild();
    return;
}

// The canonicalizer is internal to App: load the shipped type by reflection, never a copy.
var appAssembly = Assembly.Load("SavegameBunker.App");
var canonType = appAssembly.GetType("SavegameBunker.App.Infrastructure.WindowsPathCanonicalizer", throwOnError: true)!;
var canon = (IPathCanonicalizer)canonType.GetConstructor(
    BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public, Type.EmptyTypes)!.Invoke(null);

var root = Path.Combine(Path.GetTempPath(), "sbk-spike2-" + Guid.NewGuid().ToString("N")[..8]);
Directory.CreateDirectory(root);
Say($"root: {root}  fs: {new DriveInfo(root).DriveFormat}");
Say($"elevated: {IsElevated()}  session id: {Process.GetCurrentProcess().SessionId}  machine: {Environment.MachineName}");

(int Code, string Output) Cmd(string commandLine)
{
    var p = Process.Start(new ProcessStartInfo("cmd.exe", "/c " + commandLine)
    { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true })!;
    string o = p.StandardOutput.ReadToEnd() + p.StandardError.ReadToEnd();
    p.WaitForExit();
    // The console tools answer in the machine's language; keep ASCII so the output file stays portable.
    return (p.ExitCode, new string(o.Trim().Select(ch => ch < 128 ? ch : '?').ToArray()));
}

string? Canon(string path, out long ms)
{
    var sw = Stopwatch.StartNew();
    string? r = canon.Canonicalize(path);
    ms = sw.ElapsedMilliseconds;
    return r;
}

bool SafeInside(string a, string b)
{
    try { return WindowsPathComparer.IsSameOrInside(a, b); }
    catch (Exception) { return false; }
}

// Prints one line per input: canonical result, elapsed ms, and whether the overlap verdict against the
// plain target differs between the raw spelling and the canonical form.
void Probe(string label, string input, string plainTarget)
{
    string? plainCanon = Canon(plainTarget, out _);
    string? c = Canon(input, out long ms);
    bool rawVerdict = SafeInside(input, plainTarget);
    bool canonVerdict = c is not null && plainCanon is not null && SafeInside(c, plainCanon);
    Say($"  {label}: input={input}");
    Say($"    canonical={(c ?? "<null>")}  elapsed={ms} ms");
    Say($"    same-or-inside plain target: raw={rawVerdict}  canonical={canonVerdict}  (canonical == plain canonical: {c is not null && string.Equals(c, plainCanon, StringComparison.OrdinalIgnoreCase)})");
}

void Section(string title) => Say($"\n== {title} ==");

try
{
    string target = Path.Combine(root, "target");
    Directory.CreateDirectory(Path.Combine(target, "inner"));
    File.WriteAllText(Path.Combine(target, "inner", "f.txt"), "x");

    Section("S1 junction (mklink /J)");
    string junction = Path.Combine(root, "junction");
    var r = Cmd($"mklink /J \"{junction}\" \"{target}\"");
    if (r.Code != 0) Say($"  not run: {r.Output}");
    else
    {
        Probe("junction", junction, target);
        Probe("junction + inner", Path.Combine(junction, "inner"), Path.Combine(target, "inner"));
        Probe("junction + nonexistent leaf", Path.Combine(junction, "nope", "x"), Path.Combine(target, "nope", "x"));
    }

    Section("S2 directory symlink (mklink /D)");
    string symlink = Path.Combine(root, "symlink");
    r = Cmd($"mklink /D \"{symlink}\" \"{target}\"");
    if (r.Code != 0) Say($"  not run: {r.Output}");
    else Probe("symlink", symlink, target);

    Section("S3 subst");
    char? letter = null;
    for (char c = 'Z'; c >= 'D'; c--)
        if (!Directory.Exists(c + @":\")) { letter = c; break; }
    if (letter is null) Say("  not run: no free drive letter");
    else
    {
        string drive = letter + ":";
        r = Cmd($"subst {drive} \"{target}\"");
        if (r.Code != 0) Say($"  not run: {r.Output}");
        else
        {
            try
            {
                Probe("subst root", drive + @"\", target);
                Probe("subst inner", drive + @"\inner", Path.Combine(target, "inner"));
                Probe("subst nonexistent", drive + @"\nope", Path.Combine(target, "nope"));
            }
            finally { Cmd($"subst {drive} /d"); }
        }
    }

    Section("S4 8.3 short name");
    string longDir = Path.Combine(root, "A Long Directory Name");
    Directory.CreateDirectory(longDir);
    var sb = new StringBuilder(1024);
    uint len = GetShortPathNameW(longDir, sb, (uint)sb.Capacity);
    string shortDir = len == 0 ? longDir : sb.ToString();
    if (string.Equals(shortDir, longDir, StringComparison.OrdinalIgnoreCase))
        Say("  8.3 names are disabled on this volume: short name equals long name");
    else Probe("8.3", shortDir, longDir);

    Section("S5 SMB loopback through the C$ admin share");
    var shares = Cmd("net share");
    Say($"  net share exit={shares.Code}; admin share C$ listed: {shares.Output.Split('\n').Any(l => l.TrimStart().StartsWith("C$", StringComparison.OrdinalIgnoreCase))}");
    Say($"  Server service: {Cmd("sc query LanmanServer").Output.Split('\n').FirstOrDefault(l => l.Contains("STATE"))?.Trim()}");
    string drivePart = Path.GetPathRoot(root)!.TrimEnd('\\').TrimEnd(':');
    string rest = root[3..];
    foreach (string server in new[] { "localhost", "127.0.0.1", Environment.MachineName, "[::1]" })
    {
        string unc = $@"\\{server}\{drivePart}$\{rest}";
        Say($"  server={server}");
        Probe("admin share", unc, root);
        Probe("admin share + target", Path.Combine(unc, "target", "inner"), Path.Combine(target, "inner"));
    }

    Section("S6 drive mapped with net use to \\\\localhost\\C$");
    char? mapLetter = null;
    for (char c = 'Y'; c >= 'D'; c--)
        if (!Directory.Exists(c + @":\")) { mapLetter = c; break; }
    if (mapLetter is null) Say("  not run: no free drive letter");
    else
    {
        string mdrive = mapLetter + ":";
        r = Cmd($"net use {mdrive} \\\\localhost\\{drivePart}$ /persistent:no");
        if (r.Code != 0) Say($"  not run or denied: {r.Output.Replace('\r', ' ').Replace('\n', ' ')}");
        else
        {
            try
            {
                string mapped = mdrive + @"\" + rest;
                Probe("mapped drive", mapped, root);
                Probe("mapped drive root", mdrive + @"\", drivePart + @":\");
            }
            finally { Cmd($"net use {mdrive} /delete /y"); }
        }
    }

    Section("S7 volume GUID path of the system volume");
    r = Cmd("mountvol " + drivePart + @":\ /L");
    string guidRoot = r.Output.Trim();
    if (r.Code != 0 || !guidRoot.StartsWith(@"\\?\Volume{", StringComparison.Ordinal))
        Say($"  not run: {r.Output}");
    else
    {
        string viaGuid = guidRoot + rest;
        Probe("volume guid", viaGuid, root);
        Probe("volume guid, DOS form of the same", @"\\?\" + root, root);
    }

    Section("S8 dead SMB share \\\\192.0.2.1\\share\\x (TEST-NET-1)");
    var times = new List<long>();
    for (int i = 1; i <= 3; i++)
    {
        var sw = Stopwatch.StartNew();
        string? result = "<unfinished>";
        var worker = Task.Run(() => canon.Canonicalize(@"\\192.0.2.1\share\x"));
        bool done = worker.Wait(TimeSpan.FromSeconds(60));
        if (done) result = worker.Result ?? "<null>";
        sw.Stop();
        times.Add(sw.ElapsedMilliseconds);
        Say($"  attempt {i}: {(done ? "returned" : "still running after the 60 s cap")} {result} after {sw.ElapsedMilliseconds} ms");
    }
    Say($"  min={times.Min()} ms  max={times.Max()} ms");

    Section("S9 nonexistent subfolder, trailing separator, '..' segments");
    Probe("nonexistent subfolder", Path.Combine(target, "no", "such", "dir"), Path.Combine(target, "no", "such", "dir"));
    Probe("trailing separator", target + @"\", target);
    Probe("dot-dot segments", Path.Combine(target, "inner", "..", "inner"), Path.Combine(target, "inner"));
    Probe("dot-dot into a missing folder", Path.Combine(target, "missing", "..", "inner"), Path.Combine(target, "inner"));

    Section("S10 mutex Global\\SavegameBunker.<SID>");
    string sid = WindowsIdentity.GetCurrent().User!.Value;
    string name = "Global\\SavegameBunker." + sid;
    using var mutex = new Mutex(false, name, out bool createdNew);
    Say($"  parent: createdNew={createdNew}  elevated={IsElevated()}  session id={Process.GetCurrentProcess().SessionId}");
    var child = Process.Start(new ProcessStartInfo(Environment.ProcessPath!, "--child")
    { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true })!;
    string childOut = child.StandardOutput.ReadToEnd() + child.StandardError.ReadToEnd();
    child.WaitForExit();
    Say("  child: " + childOut.Trim().Replace("\r\n", " | "));
    Say("  cross-session (RDP, fast user switching): not run, one logon session only; the OD25 rule counts UnauthorizedAccessException as running");
}
finally
{
    try
    {
        // Links first, with rmdir: a recursive delete must never walk through a junction into its target.
        foreach (string link in new[] { Path.Combine(root, "junction"), Path.Combine(root, "symlink") })
            if (Directory.Exists(link) || File.Exists(link)) Cmd($"rmdir \"{link}\"");
        Directory.Delete(root, recursive: true);
    }
    catch (Exception ex) { Say($"cleanup warning: {ex.GetType().Name}: {ex.Message}"); }
}

static bool IsElevated()
{
    using var id = WindowsIdentity.GetCurrent();
    return new WindowsPrincipal(id).IsInRole(WindowsBuiltInRole.Administrator);
}

static void RunChild()
{
    string sid = WindowsIdentity.GetCurrent().User!.Value;
    string name = "Global\\SavegameBunker." + sid;
    try
    {
        using var m = new Mutex(false, name, out bool createdNew);
        Console.WriteLine($"createdNew={createdNew} elevated={IsElevated()} session id={Process.GetCurrentProcess().SessionId}");
    }
    catch (Exception ex)
    {
        Console.WriteLine($"exception={ex.GetType().Name} hresult=0x{ex.HResult:X8}");
    }
}

[System.Runtime.InteropServices.DllImport("kernel32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
static extern uint GetShortPathNameW(string lpszLongPath, StringBuilder lpszShortPath, uint cchBuffer);
