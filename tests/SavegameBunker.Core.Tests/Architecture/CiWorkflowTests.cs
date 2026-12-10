namespace SavegameBunker.Core.Tests.Architecture;

/// <summary>
/// ARCH-06: CI proves the portable engine on Linux as well as on Windows. A text-level guard over
/// <c>.github/workflows/test.yml</c>, so a trigger, a runner, a project or a gate flag cannot be
/// dropped by a later edit without a red test. It reads lines, not YAML: the workflow uses block
/// style for everything except the branch lists, which are single-line flow sequences.
/// </summary>
/// <remarks>
/// The three mitigations of the plan's threat register live here too: every <c>uses:</c> line is
/// pinned by full commit SHA (T-02-36), the token holds <c>contents: read</c> only and no secret is
/// referenced (T-02-37), and both jobs run the pending-skip gate with its result floors (T-02-38).
/// </remarks>
public sealed class CiWorkflowTests
{
    private const string WindowsJob = "test";
    private const string LinuxJob = "test-linux";
    private const string GateCommand = "run: ./scripts/check-test-skips.ps1";

    [Fact]
    public void Push_runs_on_dev_refactoring_and_main()
    {
        IReadOnlyList<string> push = SubBlock(TopLevelBlock(WorkflowLines(), "on:"), "  push:");

        Assert.Equal(["dev/refactoring", "main"], [.. FlowItems(push, "branches:").Order(StringComparer.Ordinal)]);
    }

    [Fact]
    public void Pull_requests_to_main_workflow_call_and_workflow_dispatch_are_triggers()
    {
        IReadOnlyList<string> triggers = TopLevelBlock(WorkflowLines(), "on:");

        Assert.Equal(["main"], FlowItems(SubBlock(triggers, "  pull_request:"), "branches:"));
        Assert.Contains("  workflow_call:", triggers);
        Assert.Contains("  workflow_dispatch:", triggers);
    }

    [Fact]
    public void The_token_holds_contents_read_only_and_no_job_widens_it_or_names_a_secret()
    {
        IReadOnlyList<string> lines = WorkflowLines();

        Assert.Equal(["  contents: read"], TopLevelBlock(lines, "permissions:"));
        Assert.Single(CodeLines(lines), line => line.Trim() == "permissions:");
        Assert.DoesNotContain(CodeLines(lines), line => line.Contains("secrets", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Job_test_runs_on_windows_and_job_test_linux_runs_on_ubuntu()
    {
        IReadOnlyList<string> lines = WorkflowLines();

        Assert.Contains("    runs-on: windows-latest", JobBlock(lines, WindowsJob));
        Assert.Contains("    runs-on: ubuntu-latest", JobBlock(lines, LinuxJob));
    }

    [Fact]
    public void Every_action_is_pinned_by_a_full_commit_sha()
    {
        string[] references = [.. UsesReferences(WorkflowLines())];

        // Three actions per job: checkout, setup-dotnet and cache.
        Assert.True(references.Length >= 6, $"Expected at least 6 uses: lines, found {references.Length}.");
        string[] unpinned = [.. references.Where(reference => !IsShaPinned(reference))];
        Assert.True(unpinned.Length == 0, "Actions not pinned by a 40-hex commit SHA: " + string.Join(", ", unpinned));
    }

    [Theory]
    [InlineData("actions/checkout@3d3c42e5aac5ba805825da76410c181273ba90b1", true)]
    [InlineData("actions/checkout@v4", false)]
    [InlineData("actions/checkout@main", false)]
    [InlineData("actions/checkout@3d3c42e5aac5ba805825da76410c181273ba90b", false)]
    [InlineData("actions/checkout@3d3c42e5aac5ba805825da76410c181273ba90bg", false)]
    [InlineData("actions/checkout", false)]
    public void The_pin_check_accepts_only_a_full_sha(string reference, bool expected) =>
        Assert.Equal(expected, IsShaPinned(reference));

    [Fact]
    public void The_windows_gate_requires_at_least_one_v1_and_one_v2_result()
    {
        string gate = GateLine(JobBlock(WorkflowLines(), WindowsJob));

        Assert.Contains("-MinV1Results 1", gate, StringComparison.Ordinal);
        Assert.Contains("-MinV2Results 1", gate, StringComparison.Ordinal);
        Assert.Contains("-AllowanceFile scripts/skip-allowance.json", gate, StringComparison.Ordinal);
    }

    [Fact]
    public void The_linux_job_builds_and_tests_core_and_the_v2_acceptance_suite_and_gates_on_v2_results()
    {
        IReadOnlyList<string> job = JobBlock(WorkflowLines(), LinuxJob);
        string[] commands = [.. job.Select(line => line.Trim()).Where(line => line.StartsWith("run: dotnet ", StringComparison.Ordinal))];

        foreach (string verb in new[] { "build", "test" })
        {
            foreach (string project in new[] { "tests/SavegameBunker.Core.Tests", "tests/SavegameBunker.Acceptance" })
            {
                Assert.True(
                    commands.Any(command => Tokens(command).Contains(verb) && Tokens(command).Contains(project)),
                    $"The Linux job has no 'dotnet {verb} {project}' command.");
            }
        }

        // The Windows-only projects (WPF App, the solution, the V1 suite) cannot build on this runner.
        Assert.DoesNotContain(commands, command => command.Contains(".sln", StringComparison.Ordinal)
            || command.Contains("SavegameBunker.App", StringComparison.Ordinal)
            || command.Contains("Acceptance.V1", StringComparison.Ordinal));

        string gate = GateLine(job);
        Assert.Contains("-MinV2Results 1", gate, StringComparison.Ordinal);
        Assert.Contains("-AllowanceFile scripts/skip-allowance.json", gate, StringComparison.Ordinal);
    }

    [Fact]
    public void Both_jobs_fail_when_the_gate_script_is_missing_on_dev_refactoring()
    {
        IReadOnlyList<string> lines = WorkflowLines();

        foreach (string job in new[] { WindowsJob, LinuxJob })
        {
            IReadOnlyList<string> block = JobBlock(lines, job);
            Assert.Contains(block, line => line.Contains("hashFiles('scripts/check-test-skips.ps1') == ''", StringComparison.Ordinal));
            Assert.Contains(block, line => line.Contains("hashFiles('scripts/check-test-skips.ps1') != ''", StringComparison.Ordinal));
        }
    }

    private static bool IsShaPinned(string reference)
    {
        int at = reference.LastIndexOf('@');
        if (at < 0)
            return false;

        string revision = reference[(at + 1)..];
        return revision.Length == 40 && revision.All(char.IsAsciiHexDigit);
    }

    // The single run: line that invokes the gate, so the guard steps that only mention the script do not count.
    private static string GateLine(IReadOnlyList<string> job) =>
        Assert.Single(job.Select(line => line.Trim()), line => line.StartsWith(GateCommand, StringComparison.Ordinal));

    private static string[] Tokens(string command) => command.Split(' ', StringSplitOptions.RemoveEmptyEntries);

    // The workflow's lines without trailing whitespace, so CRLF and LF checkouts read alike.
    private static string[] WorkflowLines()
    {
        string file = Path.Combine(RepoPaths.Root, ".github", "workflows", "test.yml");
        return [.. File.ReadAllLines(file).Select(line => line.TrimEnd())];
    }

    private static IEnumerable<string> CodeLines(IEnumerable<string> lines) =>
        lines.Where(line => line.Trim().Length > 0 && !line.TrimStart().StartsWith('#'));

    // The code lines indented under a top-level key such as "on:", up to the next unindented code line.
    // Blank and comment lines are dropped, so a comment can never read as workflow content.
    private static List<string> TopLevelBlock(IReadOnlyList<string> lines, string key)
    {
        int start = IndexOf(lines, key);
        List<string> block = [];
        for (int i = start + 1; i < lines.Count; i++)
        {
            string line = lines[i];
            string trimmed = line.Trim();
            if (trimmed.Length == 0 || trimmed[0] == '#')
                continue;
            if (line[0] != ' ')
                break;
            block.Add(line);
        }

        return block;
    }

    // The lines under a key inside a block, up to the next line at the key's own indentation.
    private static List<string> SubBlock(IReadOnlyList<string> block, string key)
    {
        int start = IndexOf(block, key);
        int indent = key.Length - key.TrimStart().Length;
        List<string> sub = [];
        for (int i = start + 1; i < block.Count; i++)
        {
            string line = block[i];
            if (line.Length - line.TrimStart().Length <= indent)
                break;
            sub.Add(line);
        }

        return sub;
    }

    // The items of a one-line flow sequence such as "branches: [dev/refactoring, main]".
    private static string[] FlowItems(IReadOnlyList<string> block, string key)
    {
        string line = Assert.Single(block.Select(candidate => candidate.Trim()), candidate => candidate.StartsWith(key, StringComparison.Ordinal));
        int open = line.IndexOf('[', StringComparison.Ordinal);
        int close = line.IndexOf(']', StringComparison.Ordinal);
        Assert.True(open >= 0 && close > open, $"'{line}' is not a one-line flow sequence.");
        return [.. line[(open + 1)..close].Split(',').Select(item => item.Trim())];
    }

    // The lines of one job under the top-level "jobs:" key; a job header is a line with exactly two
    // leading spaces that ends in a colon.
    private static List<string> JobBlock(IReadOnlyList<string> lines, string jobId)
    {
        List<string> jobs = TopLevelBlock(lines, "jobs:");
        int start = IndexOf(jobs, "  " + jobId + ":");
        List<string> block = [];
        for (int i = start + 1; i < jobs.Count && !IsJobHeader(jobs[i]); i++)
            block.Add(jobs[i]);

        return block;
    }

    private static bool IsJobHeader(string line) =>
        line.Length > 3 && line.StartsWith("  ", StringComparison.Ordinal) && line[2] != ' ' && line[2] != '#'
        && line.EndsWith(':');

    // "owner/name@ref" for every non-local uses: line outside comments.
    private static IEnumerable<string> UsesReferences(IEnumerable<string> lines)
    {
        foreach (string line in CodeLines(lines))
        {
            string trimmed = line.Trim().TrimStart('-', ' ');
            if (!trimmed.StartsWith("uses:", StringComparison.Ordinal))
                continue;

            string reference = trimmed["uses:".Length..].Trim().Split(' ')[0];
            if (!reference.StartsWith("./", StringComparison.Ordinal))
                yield return reference;
        }
    }

    private static int IndexOf(IReadOnlyList<string> lines, string exactLine)
    {
        for (int i = 0; i < lines.Count; i++)
        {
            if (lines[i] == exactLine)
                return i;
        }

        Assert.Fail($"The workflow has no line '{exactLine}'.");
        return -1;
    }
}
