// Compression-level measurement for the backup writer (assumption A2 of phase 4).
//
// Usage:  dotnet run -c Release -- <folder> [<folder> ...]     measures real folders
//         dotnet run -c Release -- --synthetic                 measures three generated sets
//
// For each set it packs every file with ZipArchive at CompressionLevel.Optimal and at Fastest into a temp
// file, then reads every entry back to the end (what the verifier does). It prints set labels and figures,
// never a path, so the output can be committed. Each figure is the median of three runs after one warm-up.
using System.Diagnostics;
using System.IO.Compression;
using System.Text;

const int Runs = 3;
List<(string Label, string Folder)> sets = [];
string? generated = null;

if (args.Length == 1 && args[0] == "--synthetic")
{
    generated = Path.Combine(Path.GetTempPath(), "sgb-spike-" + Guid.NewGuid().ToString("N")[..8]);
    sets.Add(("set A (many small text files)", Generate(Path.Combine(generated, "a"), TextSet)));
    sets.Add(("set B (structured binary)", Generate(Path.Combine(generated, "b"), StructuredSet)));
    sets.Add(("set C (mostly incompressible)", Generate(Path.Combine(generated, "c"), IncompressibleSet)));
}
else
{
    for (int i = 0; i < args.Length; i++)
    {
        sets.Add(($"set {(char)('A' + i)} (folder from the command line)", args[i]));
    }
}

if (sets.Count == 0)
{
    Console.WriteLine("Pass one or more folders, or --synthetic.");
    return 1;
}

StringBuilder output = new();
void Say(string line)
{
    Console.WriteLine(line);
    output.AppendLine(line);
}

Say($"Runtime {Environment.Version}, {Environment.ProcessorCount} logical processors, median of {Runs} runs after one warm-up.");
Say("| Set | Files | Source MB | Level | Archive MB | Ratio | Pack ms | Verify ms |");
Say("|-----|-------|-----------|-------|------------|-------|---------|-----------|");

List<string> summary = [];
foreach ((string label, string folder) in sets)
{
    string[] files = Directory.GetFiles(folder, "*", SearchOption.AllDirectories);
    long source = files.Sum(f => new FileInfo(f).Length);
    Dictionary<CompressionLevel, (double Pack, double Verify, long Size)> results = [];
    foreach (CompressionLevel level in new[] { CompressionLevel.Optimal, CompressionLevel.Fastest })
    {
        Measure(folder, files, level);
        List<double> packs = [];
        List<double> verifies = [];
        long size = 0;
        for (int run = 0; run < Runs; run++)
        {
            (double pack, double verify, long archive) = Measure(folder, files, level);
            packs.Add(pack);
            verifies.Add(verify);
            size = archive;
        }

        double packMedian = packs.Order().ElementAt(Runs / 2);
        double verifyMedian = verifies.Order().ElementAt(Runs / 2);
        results[level] = (packMedian, verifyMedian, size);
        Say($"| {label} | {files.Length} | {source / 1048576.0:F1} | {level} | {size / 1048576.0:F1} | {(double)size / Math.Max(1, source):F2} | {packMedian:F0} | {verifyMedian:F0} |");
    }

    var optimal = results[CompressionLevel.Optimal];
    var fastest = results[CompressionLevel.Fastest];
    summary.Add($"{label}: Fastest packs {optimal.Pack / fastest.Pack:F2}x as fast and makes the archive {(fastest.Size - optimal.Size) * 100.0 / Math.Max(1, optimal.Size):F1} % larger.");
}

Say(string.Empty);
foreach (string line in summary)
{
    Say(line);
}

if (generated is not null)
{
    Directory.Delete(generated, recursive: true);
}

File.WriteAllText("spike-output.txt", output.ToString());
return 0;

static (double PackMs, double VerifyMs, long ArchiveBytes) Measure(string root, string[] files, CompressionLevel level)
{
    string archive = Path.Combine(Path.GetTempPath(), "sgb-spike-" + Guid.NewGuid().ToString("N")[..8] + ".zip");
    try
    {
        Stopwatch pack = Stopwatch.StartNew();
        using (FileStream stream = File.Create(archive))
        using (ZipArchive zip = new(stream, ZipArchiveMode.Create))
        {
            foreach (string file in files)
            {
                ZipArchiveEntry entry = zip.CreateEntry(Path.GetRelativePath(root, file).Replace('\\', '/'), level);
                using Stream target = entry.Open();
                using FileStream source = File.OpenRead(file);
                source.CopyTo(target);
            }
        }

        pack.Stop();
        long size = new FileInfo(archive).Length;

        Stopwatch verify = Stopwatch.StartNew();
        using (ZipArchive zip = ZipFile.OpenRead(archive))
        {
            foreach (ZipArchiveEntry entry in zip.Entries)
            {
                using Stream stream = entry.Open();
                stream.CopyTo(Stream.Null);
            }
        }

        verify.Stop();
        return (pack.Elapsed.TotalMilliseconds, verify.Elapsed.TotalMilliseconds, size);
    }
    finally
    {
        File.Delete(archive);
    }
}

static string Generate(string folder, Action<string, Random> fill)
{
    Directory.CreateDirectory(folder);
    fill(folder, new Random(42));
    return folder;
}

// Many small JSON-like records: what a text-based save or a settings tree looks like.
static void TextSet(string folder, Random random)
{
    for (int i = 0; i < 3000; i++)
    {
        string directory = Path.Combine(folder, "slot" + (i % 30));
        Directory.CreateDirectory(directory);
        StringBuilder text = new();
        int records = random.Next(20, 120);
        for (int r = 0; r < records; r++)
        {
            text.Append("{\"id\":").Append(random.Next(100000)).Append(",\"name\":\"item_").Append(random.Next(500))
                .Append("\",\"hp\":").Append(random.NextDouble().ToString("F3", System.Globalization.CultureInfo.InvariantCulture))
                .Append(",\"flags\":[").Append(random.Next(2)).Append(',').Append(random.Next(2)).Append("]}\n");
        }

        File.WriteAllText(Path.Combine(directory, "save" + i + ".json"), text.ToString());
    }
}

// Smooth float arrays and repeated records: serialized game state with structure but real entropy.
static void StructuredSet(string folder, Random random)
{
    for (int i = 0; i < 40; i++)
    {
        byte[] data = new byte[1024 * 1024];
        for (int offset = 0; offset + 8 <= data.Length; offset += 8)
        {
            BitConverter.TryWriteBytes(data.AsSpan(offset, 4), (float)Math.Sin((offset + i * 977) / 4096.0) * 100f);
            BitConverter.TryWriteBytes(data.AsSpan(offset + 4, 4), random.Next(1 << (i % 12 + 4)));
        }

        File.WriteAllBytes(Path.Combine(folder, "world" + i + ".dat"), data);
    }
}

// Already compressed or encrypted content, such as screenshots and sealed profiles, plus a little text.
static void IncompressibleSet(string folder, Random random)
{
    for (int i = 0; i < 30; i++)
    {
        byte[] data = new byte[1536 * 1024];
        random.NextBytes(data);
        File.WriteAllBytes(Path.Combine(folder, "blob" + i + ".bin"), data);
    }

    for (int i = 0; i < 5; i++)
    {
        File.WriteAllText(Path.Combine(folder, "profile" + i + ".ini"), string.Concat(Enumerable.Repeat("volume=0.8\nlanguage=en\nkeybind=W,A,S,D\n", 200)));
    }
}
