using System.Diagnostics;
using System.Text;
using SavegameBunker.Core.Tests.Architecture;

namespace SavegameBunker.Core.Tests.Guards;

/// <summary>The outcome of one nested <c>dotnet</c> invocation.</summary>
/// <param name="ExitCode">The process exit code; 0 means the build succeeded.</param>
/// <param name="Output">Standard output and standard error, in arrival order.</param>
internal sealed record FixtureBuildResult(int ExitCode, string Output);

/// <summary>
/// Builds the failing-fixture projects under <c>tests/fixtures/api-bans</c> in a child
/// <c>dotnet</c> process (RESEARCH Pattern 11). The fixtures are restored once per test process and
/// then built with <c>--no-restore</c>, so two nested builds never race on the NuGet cache or on
/// <c>obj/</c> state; the collection that calls this class runs without parallelism for the same
/// reason.
/// </summary>
internal static class FixtureBuild
{
    private static readonly TimeSpan RestoreTimeout = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan BuildTimeout = TimeSpan.FromMinutes(3);

    private static readonly Lazy<string> Restored = new(RestoreAll);

    /// <summary>The folder holding every API-ban fixture project.</summary>
    public static string FixtureRoot => Path.Combine(RepoPaths.Tests, "fixtures", "api-bans");

    /// <summary>The fixture project's source file, for tests that read a line back.</summary>
    public static string SourceFile(string fixtureName, string fileName) =>
        Path.Combine(FixtureRoot, fixtureName, fileName);

    /// <summary>
    /// Restores every fixture project (once per process; a failed restore is rethrown on every
    /// later call).
    /// </summary>
    public static void Restore() => _ = Restored.Value;

    /// <summary>
    /// Builds one fixture project. The caller reads the exit code and the compiler output, because
    /// a violating fixture is expected to fail.
    /// </summary>
    public static FixtureBuildResult Build(string fixtureName)
    {
        Restore();
        string project = Path.Combine(FixtureRoot, fixtureName, fixtureName + ".csproj");
        return Run(
            Path.GetDirectoryName(project)!,
            BuildTimeout,
            "build", project, "--no-restore", "-nologo", "-v:q", "-nodeReuse:false", "-p:TreatWarningsAsErrors=true");
    }

    private static string RestoreAll()
    {
        foreach (string project in Directory.EnumerateFiles(FixtureRoot, "*.csproj", SearchOption.AllDirectories)
            .Order(StringComparer.OrdinalIgnoreCase))
        {
            FixtureBuildResult result = Run(
                Path.GetDirectoryName(project)!, RestoreTimeout, "restore", project, "-nologo", "-v:q");
            if (result.ExitCode != 0)
            {
                throw new InvalidOperationException(
                    $"dotnet restore {RepoPaths.Relative(project)} exited with {result.ExitCode}.{Environment.NewLine}{result.Output}");
            }
        }

        return "restored";
    }

    private static FixtureBuildResult Run(string workingDirectory, TimeSpan timeout, params string[] arguments)
    {
        ProcessStartInfo start = new("dotnet")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = workingDirectory,
        };
        foreach (string argument in arguments)
            start.ArgumentList.Add(argument);

        StringBuilder output = new();
        using Process process = new() { StartInfo = start };
        process.OutputDataReceived += (_, e) => Append(output, e.Data);
        process.ErrorDataReceived += (_, e) => Append(output, e.Data);
        process.Start();
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();

        if (!process.WaitForExit(timeout))
        {
            process.Kill(entireProcessTree: true);
            throw new TimeoutException(
                $"dotnet {string.Join(' ', arguments)} did not finish within {timeout.TotalSeconds} s.");
        }

        // The parameterless overload also waits for the asynchronous readers to drain.
        process.WaitForExit();
        return new FixtureBuildResult(process.ExitCode, output.ToString());
    }

    private static void Append(StringBuilder target, string? line)
    {
        if (line is null)
            return;
        lock (target)
            target.AppendLine(line);
    }
}
