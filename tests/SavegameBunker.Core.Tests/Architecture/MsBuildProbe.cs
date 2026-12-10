using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;

namespace SavegameBunker.Core.Tests.Architecture;

/// <summary>One evaluated MSBuild item: its identity plus every metadata value MSBuild reported.</summary>
internal sealed record ProbeItem(string Identity, IReadOnlyDictionary<string, string> Metadata)
{
    /// <summary>The metadata value, or <see langword="null"/> when the item does not carry it.</summary>
    public string? Get(string name) => Metadata.TryGetValue(name, out string? value) ? value : null;
}

/// <summary>
/// Asks MSBuild what a project file evaluates to (<c>dotnet msbuild -getProperty / -getItem</c>)
/// by running it as a child process. Evaluation, not text parsing, is the point: a property or
/// package injected through a props file or a condition counts exactly as MSBuild would count it.
/// The probe only reads, so tests that use it can run in parallel with anything else.
/// </summary>
internal static class MsBuildProbe
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(120);

    /// <summary>Evaluated property values; a property MSBuild leaves empty comes back as <c>""</c>.</summary>
    public static IReadOnlyDictionary<string, string> GetProperties(string project, params string[] names)
    {
        using JsonDocument json = Run(project, [.. names.Select(name => "-getProperty:" + name)]);
        Dictionary<string, string> result = new(StringComparer.Ordinal);
        if (json.RootElement.TryGetProperty("Properties", out JsonElement properties))
        {
            foreach (JsonProperty property in properties.EnumerateObject())
                result[property.Name] = property.Value.GetString() ?? string.Empty;
        }

        return result;
    }

    /// <summary>The evaluated items of one item type, each with its metadata.</summary>
    public static IReadOnlyList<ProbeItem> GetItems(string project, string itemType)
    {
        using JsonDocument json = Run(project, ["-getItem:" + itemType]);
        List<ProbeItem> result = [];
        if (json.RootElement.TryGetProperty("Items", out JsonElement items)
            && items.TryGetProperty(itemType, out JsonElement list))
        {
            foreach (JsonElement item in list.EnumerateArray())
            {
                Dictionary<string, string> metadata = new(StringComparer.Ordinal);
                foreach (JsonProperty property in item.EnumerateObject())
                    metadata[property.Name] = property.Value.GetString() ?? string.Empty;
                result.Add(new ProbeItem(metadata.GetValueOrDefault("Identity", string.Empty), metadata));
            }
        }

        return result;
    }

    private static JsonDocument Run(string project, IEnumerable<string> switches)
    {
        ProcessStartInfo start = new("dotnet")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = Path.GetDirectoryName(project) ?? RepoPaths.Root,
        };
        start.ArgumentList.Add("msbuild");
        start.ArgumentList.Add(project);
        foreach (string option in switches)
            start.ArgumentList.Add(option);

        StringBuilder output = new();
        StringBuilder error = new();
        using Process process = new() { StartInfo = start };
        process.OutputDataReceived += (_, e) => Append(output, e.Data);
        process.ErrorDataReceived += (_, e) => Append(error, e.Data);
        process.Start();
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();

        if (!process.WaitForExit(Timeout))
        {
            process.Kill(entireProcessTree: true);
            throw new TimeoutException(
                $"dotnet msbuild {project} did not finish within {Timeout.TotalSeconds} s.");
        }

        // The parameterless overload also waits for the asynchronous readers to drain.
        process.WaitForExit();
        if (process.ExitCode != 0)
        {
            throw new InvalidOperationException(string.Create(CultureInfo.InvariantCulture,
                $"dotnet msbuild {project} exited with {process.ExitCode}.{Environment.NewLine}{output}{Environment.NewLine}{error}"));
        }

        return JsonDocument.Parse(output.ToString());
    }

    private static void Append(StringBuilder target, string? line)
    {
        if (line is null)
            return;
        lock (target)
            target.AppendLine(line);
    }
}
