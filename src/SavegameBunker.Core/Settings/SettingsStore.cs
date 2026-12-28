using System.Diagnostics.CodeAnalysis;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using SavegameBunker.Core.Catalog;
using SavegameBunker.Core.IO;
using SavegameBunker.Core.Logging;

namespace SavegameBunker.Core.Settings;

/// <summary>
/// Reads and writes <c>settings.json</c>, the machine-level preferences of APP-09: window state, the last catalog and
/// the log level. The file is optional, every entry in it is optional, and the app never depends on it.
/// </summary>
/// <remarks>
/// <para>
/// Reading is strict: the default <see cref="JsonNode"/> parser accepts neither comments nor trailing commas, so a file
/// with either is "unparsable" and is left alone, not repaired (OD23: the file is documented as comment-free). Each entry
/// is then checked on its own. An entry that is present and wrong falls back to its default and is named in
/// <see cref="SettingsLoad.InvalidEntries"/>; the entries around it keep their values.
/// </para>
/// <para>
/// A save re-reads the file, sets only the entries this app owns in the parsed <see cref="JsonObject"/> and writes the whole
/// object back, so an entry a later version added survives with its value and its place. It writes to a hidden
/// sibling and renames it onto the file, so a crash leaves the old file or the new one and never half of either. A file that
/// does not parse is never written, because it may be open in the user's editor. A settings problem never stops the app:
/// <see cref="SaveAsync"/> reports false and the caller carries on.
/// </para>
/// <para>
/// The values are the ones the file names (PA-08): <c>windowState</c> (<c>left</c>, <c>top</c>, <c>width</c>, <c>height</c>,
/// <c>maximized</c>, <c>lastGame</c>), <c>lastCatalog</c> and <c>logLevel</c>. The backup folder is not among them
/// (OD2); a setting never chooses which catalog loads.
/// </para>
/// </remarks>
[SuppressMessage(
    "Design",
    "CA1001:Types that own disposable fields should be disposable",
    Justification = "The gate never exposes its wait handle, so it holds no unmanaged resource to release.")]
public sealed class SettingsStore
{
    /// <summary>
    /// The largest magnitude a position or size may have. No screen is wider than this in device-independent
    /// units, so a larger number is a hand-edit slip or a damaged value, not a position.
    /// </summary>
    private const double Limit = 100_000;

    private static readonly JsonDocumentOptions StrictOptions = new() { AllowDuplicateProperties = false };

    private static readonly JsonSerializerOptions WriteOptions = new()
    {
        WriteIndented = true,
        NewLine = "\n",
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private static ReadOnlySpan<byte> Utf8Bom => [0xEF, 0xBB, 0xBF];

    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);

    private readonly IFileOperations _files;
    private readonly SemaphoreSlim _gate = new(1, 1);

    /// <summary>Creates the store for <c>settings.json</c> in the local data root of <paramref name="locations"/>.</summary>
    /// <param name="files">The file seam every write goes through.</param>
    /// <param name="locations">Where the local data root is.</param>
    public SettingsStore(IFileOperations files, AppLocations locations)
    {
        ArgumentNullException.ThrowIfNull(files);
        ArgumentNullException.ThrowIfNull(locations);
        _files = files;
        FilePath = Path.Combine(locations.LocalDataRoot, "settings.json");
    }

    /// <summary>The settings file, which may not exist.</summary>
    public string FilePath { get; }

    /// <summary>
    /// Reads the settings. A missing file, an empty object and a file of unknown entries all give the defaults. A file that
    /// cannot be read (locked by an editor, say) counts as unparsable: what cannot be read must not be written over either.
    /// </summary>
    /// <param name="cancellationToken">Cancels the read.</param>
    public async Task<SettingsLoad> LoadAsync(CancellationToken cancellationToken)
    {
        var (root, unparsable) = await ReadRootAsync(cancellationToken).ConfigureAwait(false);
        if (unparsable)
        {
            return new SettingsLoad(SettingsData.Default, Unparsable: true, []);
        }

        var invalid = new List<string>();
        var data = root is null ? SettingsData.Default : ReadData(root, invalid);
        return new SettingsLoad(data, Unparsable: false, invalid);
    }

    /// <summary>
    /// Writes <paramref name="data"/> into the file, keeping every entry it does not own. A null window, game or catalog
    /// removes its entry; a window that could not be loaded again (not finite, out of range, smaller than 1) is treated as
    /// null, so a save never makes a file the next load would reject.
    /// </summary>
    /// <param name="data">The values to write.</param>
    /// <param name="cancellationToken">Cancels the save before the file is replaced.</param>
    /// <returns>True when the file was written; false when it does not parse or the disk refused the write.</returns>
    public async Task<bool> SaveAsync(SettingsData data, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(data);
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var (root, unparsable) = await ReadRootAsync(cancellationToken).ConfigureAwait(false);
            if (unparsable)
            {
                return false;
            }

            root ??= [];
            Apply(root, data);
            var bytes = Utf8NoBom.GetBytes(root.ToJsonString(WriteOptions) + "\n");
            return await WriteAsync(bytes, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>The parsed object, null for a missing file; <c>Unparsable</c> for anything that is not a strict JSON object.</summary>
    private async Task<(JsonObject? Root, bool Unparsable)> ReadRootAsync(CancellationToken cancellationToken)
    {
        byte[] bytes;
        try
        {
            bytes = await File.ReadAllBytesAsync(FilePath, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            return (null, false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return (null, true);
        }

        try
        {
            // A byte order mark is how some editors save UTF-8; the strict parser refuses it, but it is no reason to call the file damaged.
            ReadOnlySpan<byte> content = bytes.AsSpan().StartsWith(Utf8Bom) ? bytes.AsSpan(Utf8Bom.Length) : bytes;

            // A repeated entry is refused here: the node tree would accept it and throw at the first look at an entry.
            return JsonNode.Parse(content, documentOptions: StrictOptions) is JsonObject root ? (root, false) : (null, true);
        }
        catch (Exception ex) when (ex is JsonException or ArgumentException)
        {
            return (null, true);
        }
    }

    private static SettingsData ReadData(JsonObject root, List<string> invalid)
    {
        WindowPlacement? window = null;
        string? lastGame = null;
        if (root.TryGetPropertyValue("windowState", out var state))
        {
            if (state is JsonObject holder)
            {
                var left = ReadNumber(holder, "left", -Limit, invalid);
                var top = ReadNumber(holder, "top", -Limit, invalid);
                var width = ReadNumber(holder, "width", 1, invalid);
                var height = ReadNumber(holder, "height", 1, invalid);
                var maximized = ReadBoolean(holder, "maximized", invalid);
                if (left is { } l && top is { } t && width is { } w && height is { } h)
                {
                    window = new WindowPlacement(l, t, w, h, maximized ?? false);
                }

                lastGame = ReadText(holder, "lastGame", "windowState.lastGame", invalid);
            }
            else
            {
                invalid.Add("windowState");
            }
        }

        var catalog = ReadText(root, "lastCatalog", "lastCatalog", invalid);
        return new SettingsData(window, lastGame, catalog, ReadLogLevel(root, invalid));
    }

    private static double? ReadNumber(JsonObject holder, string key, double min, List<string> invalid)
    {
        if (!holder.TryGetPropertyValue(key, out var node))
        {
            return null;
        }

        if (node is JsonValue value
            && value.GetValueKind() == JsonValueKind.Number
            && value.TryGetValue(out double number)
            && double.IsFinite(number)
            && number >= min
            && number <= Limit)
        {
            return number;
        }

        invalid.Add("windowState." + key);
        return null;
    }

    private static bool? ReadBoolean(JsonObject holder, string key, List<string> invalid)
    {
        if (!holder.TryGetPropertyValue(key, out var node))
        {
            return null;
        }

        if (node is JsonValue value && (value.GetValueKind() is JsonValueKind.True or JsonValueKind.False) && value.TryGetValue(out bool flag))
        {
            return flag;
        }

        invalid.Add("windowState." + key);
        return null;
    }

    private static string? ReadText(JsonObject holder, string key, string name, List<string> invalid)
    {
        if (!holder.TryGetPropertyValue(key, out var node))
        {
            return null;
        }

        if (node is JsonValue value
            && value.GetValueKind() == JsonValueKind.String
            && value.TryGetValue(out string? text)
            && !string.IsNullOrWhiteSpace(text))
        {
            return text;
        }

        invalid.Add(name);
        return null;
    }

    private static LogLevel ReadLogLevel(JsonObject root, List<string> invalid)
    {
        if (!root.TryGetPropertyValue("logLevel", out var node))
        {
            return LogLevel.Info;
        }

        if (node is JsonValue value && value.GetValueKind() == JsonValueKind.String && value.TryGetValue(out string? name))
        {
            foreach (var level in Enum.GetValues<LogLevel>())
            {
                if (string.Equals(name, LogLevelNames.Of(level), StringComparison.OrdinalIgnoreCase))
                {
                    return level;
                }
            }
        }

        invalid.Add("logLevel");
        return LogLevel.Info;
    }

    private static bool IsLoadable(WindowPlacement window) =>
        IsWithin(window.Left, -Limit) && IsWithin(window.Top, -Limit) && IsWithin(window.Width, 1) && IsWithin(window.Height, 1);

    private static bool IsWithin(double value, double min) => double.IsFinite(value) && value >= min && value <= Limit;

    /// <summary>Sets the entries this store owns and leaves every other entry, and the place of every entry, as it is.</summary>
    private static void Apply(JsonObject root, SettingsData data)
    {
        var window = root["windowState"] as JsonObject;
        var created = window is null;
        window ??= [];

        SetPlacement(window, data.Window);
        SetOrRemove(window, "lastGame", Text(data.LastGame));

        if (window.Count == 0)
        {
            root.Remove("windowState");
        }
        else if (created)
        {
            root["windowState"] = window;
        }

        SetOrRemove(root, "lastCatalog", Text(data.LastCatalog));
        root["logLevel"] = JsonValue.Create(LogLevelNames.Of(data.LogLevel));
    }

    /// <summary>Writes the five window entries, or removes them when there is no placement the next load would accept.</summary>
    private static void SetPlacement(JsonObject window, WindowPlacement? placement)
    {
        if (placement is null || !IsLoadable(placement))
        {
            foreach (var key in new[] { "left", "top", "width", "height", "maximized" })
            {
                window.Remove(key);
            }

            return;
        }

        window["left"] = JsonValue.Create(placement.Left);
        window["top"] = JsonValue.Create(placement.Top);
        window["width"] = JsonValue.Create(placement.Width);
        window["height"] = JsonValue.Create(placement.Height);
        window["maximized"] = JsonValue.Create(placement.Maximized);
    }

    private static JsonValue? Text(string? text) => string.IsNullOrWhiteSpace(text) ? null : JsonValue.Create(text);

    private static void SetOrRemove(JsonObject holder, string key, JsonNode? value)
    {
        if (value is null)
        {
            holder.Remove(key);
        }
        else
        {
            holder[key] = value;
        }
    }

    /// <summary>Writes through a hidden sibling and a rename (APP-09), creating the data folder on the first save.</summary>
    private async Task<bool> WriteAsync(byte[] bytes, CancellationToken cancellationToken)
    {
        var temp = CatalogService.TempPathFor(FilePath);
        try
        {
            await _files.CreateDirectoryAsync(Path.GetDirectoryName(FilePath)!, cancellationToken).ConfigureAwait(false);
            await _files.WriteDurableAsync(temp, bytes, cancellationToken).ConfigureAwait(false);
            if (File.Exists(FilePath))
            {
                await _files.ReplaceFileAsync(temp, FilePath, cancellationToken).ConfigureAwait(false);
            }
            else
            {
                await _files.PublishNewAsync(temp, FilePath, cancellationToken).ConfigureAwait(false);
            }

            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            await DeleteQuietlyAsync(temp).ConfigureAwait(false);
            return false;
        }
        catch (OperationCanceledException)
        {
            await DeleteQuietlyAsync(temp).ConfigureAwait(false);
            throw;
        }
    }

    /// <summary>Deletes the hidden sibling; a failure is ignored because the write error is what the caller needs.</summary>
    private async Task DeleteQuietlyAsync(string path)
    {
        try
        {
            await _files.DeleteFileAsync(path, CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // A leftover hidden temp is harmless; the next save does not depend on it.
        }
    }
}
