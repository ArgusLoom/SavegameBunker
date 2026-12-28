using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.Paths;

namespace SavegameBunker.Core.Catalog;

/// <summary>
/// The catalog file format: parse, validate, serialize and the seed template. Ported as a leaf from
/// v1 <c>GameCatalog</c>, so a v1 catalog loads the same way in v2 (SPEC "Catalog"); it touches no
/// disk, which keeps the format testable apart from the writer rules in <see cref="CatalogSession"/>.
/// </summary>
internal static class CatalogFile
{
    /// <summary>
    /// The largest catalog the app reads. A hand-edited list of games is a few kilobytes; a file far
    /// larger is not a catalog, and reading it whole would let one wrong path stall startup (T-03-01).
    /// </summary>
    internal const long MaxCatalogBytes = 4 * 1024 * 1024;

    private static readonly byte[] Utf8Bom = [0xEF, 0xBB, 0xBF];

    // Same read options as v1: hand-edited JSON with comments and trailing commas is the documented format.
    private static readonly JsonSerializerOptions ReadOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    // Same write options as v1, so a v2 write produces the file shape a v1 user already knows.
    private static readonly JsonSerializerOptions WriteOptions = new()
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    /// <summary>The seeded template as UTF-8 without a byte order mark.</summary>
    internal static byte[] SeedTemplateBytes() => Encoding.UTF8.GetBytes(SeedTemplate);

    /// <summary>
    /// Parses and validates catalog bytes. A file that is not a catalog at all (bad JSON, a null
    /// root, a null games list, a games entry that is not an object, or too large) comes back
    /// malformed with no data; any other problem drops just the entry and is reported with its line.
    /// </summary>
    /// <param name="content">The file's bytes as read.</param>
    /// <param name="paths">Expands <c>backupRoot</c> so an unusable one is reported at load, not at the first backup.</param>
    /// <param name="catalogDirectory">The folder a relative <c>backupRoot</c> resolves against.</param>
    internal static CatalogParse Parse(ReadOnlySpan<byte> content, PathResolver paths, string? catalogDirectory)
    {
        if (content.Length > MaxCatalogBytes)
        {
            return CatalogParse.Malformed($"The file is larger than {MaxCatalogBytes} bytes.");
        }

        if (content.StartsWith(Utf8Bom))
        {
            content = content[Utf8Bom.Length..];
        }

        CatalogDocument? raw;
        try
        {
            raw = JsonSerializer.Deserialize<CatalogDocument>(content, ReadOptions);
        }
        catch (JsonException ex)
        {
            return CatalogParse.Malformed(ex.Message);
        }

        if (raw is null)
        {
            return CatalogParse.Malformed("The file holds null instead of a catalog object.");
        }

        if (raw.Games is null)
        {
            return CatalogParse.Malformed("\"games\" is null instead of a list.");
        }

        return Validate(raw, raw.Games, EntryLines(content), paths, catalogDirectory);
    }

    /// <summary>
    /// Serializes <paramref name="data"/> as UTF-8 without a byte order mark. The games are written as
    /// a stable projection ordered by display name ignoring case, so equal names never swap and the
    /// caller's list is never reordered (BHV-CATALOG-014 to 018).
    /// </summary>
    internal static byte[] Serialize(CatalogData data)
    {
        var document = new CatalogDocument
        {
            BackupRoot = data.BackupRootTemplate,
            Games = [.. data.Games
                .OrderBy(g => g.DisplayName, StringComparer.OrdinalIgnoreCase)
                .Select(g => new GameEntry { Id = g.Id, DisplayName = g.DisplayName, SaveDirTemplate = g.SaveDirTemplate, Unknown = g.Unknown })],
            Unknown = data.Unknown,
        };
        return JsonSerializer.SerializeToUtf8Bytes(document, WriteOptions);
    }

    /// <summary>
    /// The 1-based position of the first game in <paramref name="data"/> that a load would drop: no usable
    /// id, a blank display name or save folder, or an id an earlier entry already has. These are the rules
    /// <see cref="Validate"/> applies, so a file the writer produces always loads back whole (WR-01).
    /// Null when every game is one the loader keeps.
    /// </summary>
    internal static int? FirstInvalidPosition(CatalogData data)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < data.Games.Count; i++)
        {
            var game = data.Games[i];
            if (game is null
                || !GameId.IsValid(game.Id)
                || string.IsNullOrWhiteSpace(game.DisplayName)
                || string.IsNullOrWhiteSpace(game.SaveDirTemplate)
                || !seen.Add(game.Id))
            {
                return i + 1;
            }
        }

        return null;
    }

    /// <summary>
    /// Drops entries the app could not act on later and says why now, at load, instead of as a
    /// puzzling failure when a button is pressed. The order of the checks is v1's.
    /// </summary>
    private static CatalogParse Validate(
        CatalogDocument raw,
        List<GameEntry?> entries,
        List<int> lines,
        PathResolver paths,
        string? catalogDirectory)
    {
        var problems = new List<CatalogProblem>();
        var games = new List<CatalogGame>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        if (!string.IsNullOrWhiteSpace(raw.BackupRoot) && !paths.Resolve(raw.BackupRoot, catalogDirectory).IsSuccess)
        {
            problems.Add(new CatalogProblem(CatalogProblemKind.UnresolvableBackupRoot, "backupRoot", 0, null));
        }

        for (var i = 0; i < entries.Count; i++)
        {
            var position = i + 1;
            int? line = i < lines.Count ? lines[i] : null;
            var entry = entries[i];
            if (entry is null)
            {
                problems.Add(new CatalogProblem(CatalogProblemKind.NullEntry, null, position, line));
                continue;
            }

            var label = string.IsNullOrWhiteSpace(entry.DisplayName) ? null : entry.DisplayName;

            if (string.IsNullOrWhiteSpace(entry.Id))
            {
                problems.Add(new CatalogProblem(CatalogProblemKind.MissingId, label, position, line));
                continue;
            }

            if (!GameId.IsValid(entry.Id))
            {
                problems.Add(new CatalogProblem(CatalogProblemKind.UnsafeId, label, position, line));
                continue;
            }

            if (string.IsNullOrWhiteSpace(entry.DisplayName))
            {
                problems.Add(new CatalogProblem(CatalogProblemKind.MissingDisplayName, entry.Id, position, line));
                continue;
            }

            if (string.IsNullOrWhiteSpace(entry.SaveDirTemplate))
            {
                problems.Add(new CatalogProblem(CatalogProblemKind.MissingSaveDir, label, position, line));
                continue;
            }

            if (!seen.Add(entry.Id))
            {
                problems.Add(new CatalogProblem(CatalogProblemKind.DuplicateId, label, position, line));
                continue;
            }

            games.Add(new CatalogGame(entry.Id, entry.DisplayName, entry.SaveDirTemplate) { Unknown = entry.Unknown });
        }

        return CatalogParse.Valid(new CatalogData(raw.BackupRoot, games) { Unknown = raw.Unknown }, problems);
    }

    /// <summary>
    /// The 1-based start line of each entry of the top-level <c>games</c> list, found with one reader
    /// pass so a damaged entry can be named by the line the user sees in the editor (D-06).
    /// </summary>
    private static List<int> EntryLines(ReadOnlySpan<byte> content)
    {
        var lines = new List<int>();
        var reader = new Utf8JsonReader(content, new JsonReaderOptions
        {
            CommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true,
        });

        var line = 1;
        var counted = 0;
        var nextIsGames = false;
        var inGames = false;
        while (reader.Read())
        {
            if (reader.CurrentDepth == 1)
            {
                if (reader.TokenType == JsonTokenType.PropertyName)
                {
                    nextIsGames = string.Equals(reader.GetString(), "games", StringComparison.OrdinalIgnoreCase);
                    continue;
                }

                if (reader.TokenType == JsonTokenType.StartArray && nextIsGames)
                {
                    // A repeated "games" key: the deserializer keeps the last one, so the lines do too.
                    lines.Clear();
                    inGames = true;
                }
                else if (reader.TokenType == JsonTokenType.EndArray)
                {
                    inGames = false;
                }

                nextIsGames = false;
                continue;
            }

            if (inGames
                && reader.CurrentDepth == 2
                && reader.TokenType is not (JsonTokenType.EndObject or JsonTokenType.EndArray))
            {
                var start = (int)reader.TokenStartIndex;
                line += content[counted..start].Count((byte)'\n');
                counted = start;
                lines.Add(line);
            }
        }

        return lines;
    }

    /// <summary>
    /// The commented template an absent catalog is seeded with (CAT-01). v1's text, plus one sentence
    /// on the safety copy, because the user should learn from the file itself that a write from the
    /// app keeps the previous version beside it (D-03).
    /// </summary>
    internal const string SeedTemplate = """
        // SavegameBunker catalog.
        //
        // This file lists the games SavegameBunker knows about and where their backups go.
        // Comments and trailing commas are allowed — but note that adding a game from the
        // application rewrites this file, and comments do not survive that.
        // Before SavegameBunker first rewrites a version of this file it has not kept yet, that
        // version is kept beside it with .bak added to its name, comments included.

        {
          // Where backups are written. A relative path is resolved next to THIS file, so an
          // executable and its catalog on a USB stick keep working whatever drive letter
          // Windows assigns them. Leave it out and SavegameBunker asks on the first backup.
          //
          // "backupRoot": "SavegameBunkerBackups",

          "games": [
            // Forward slashes are fine and save you doubling backslashes.
            //
            // Path variables: %SAVEDGAMES%, %DOCUMENTS%, %APPDATA%, %LOCALAPPDATA%, %USERPROFILE%.
            // %SAVEDGAMES% and %DOCUMENTS% are preferred over a profile-relative path: Windows
            // lets the user move both folders (OneDrive Known Folder Move relocates Documents;
            // Saved Games can be moved the same way), and a path hardcoded under %USERPROFILE%
            // stays wrong on any machine where that happened.
            //
            // {
            //   "id": "witcher3",
            //   "displayName": "The Witcher 3: Wild Hunt",
            //   "saveDirTemplate": "%DOCUMENTS%/The Witcher 3/gamesaves"
            // }
          ]
        }

        """;

    /// <summary>The JSON shape of the whole file. Mutable because the serializer fills it.</summary>
    private sealed class CatalogDocument
    {
        [JsonPropertyName("backupRoot")]
        public string? BackupRoot { get; set; }

        // Defaults to an empty list so a file without "games" loads empty, as in v1; an explicit
        // null overwrites it and is reported as malformed.
        [JsonPropertyName("games")]
        public List<GameEntry?>? Games { get; set; } = [];

        // What a newer version or the user added; a rewrite must not drop it (BHV-CATALOG-068).
        [JsonExtensionData]
        public Dictionary<string, JsonElement>? Unknown { get; set; }
    }

    /// <summary>The JSON shape of one games entry; every field may be missing in a hand-edited file.</summary>
    private sealed class GameEntry
    {
        [JsonPropertyName("id")]
        public string? Id { get; set; }

        [JsonPropertyName("displayName")]
        public string? DisplayName { get; set; }

        [JsonPropertyName("saveDirTemplate")]
        public string? SaveDirTemplate { get; set; }

        // What a newer version or the user added; a rewrite must not drop it (BHV-CATALOG-068).
        [JsonExtensionData]
        public Dictionary<string, JsonElement>? Unknown { get; set; }
    }
}

/// <summary>The result of <see cref="CatalogFile.Parse"/>: valid data with its problems, or malformed with a diagnostic.</summary>
internal sealed class CatalogParse
{
    private CatalogParse(CatalogData? data, IReadOnlyList<CatalogProblem> problems, string? malformedDetail)
    {
        Data = data;
        Problems = problems;
        MalformedDetail = malformedDetail;
    }

    /// <summary>The valid games and backup root; null when the file is malformed.</summary>
    internal CatalogData? Data { get; }

    /// <summary>The dropped entries and the rejected backup root.</summary>
    internal IReadOnlyList<CatalogProblem> Problems { get; }

    /// <summary>Why the file is not a catalog, for the log only; null when it parsed.</summary>
    internal string? MalformedDetail { get; }

    internal static CatalogParse Valid(CatalogData data, IReadOnlyList<CatalogProblem> problems) => new(data, problems, null);

    internal static CatalogParse Malformed(string detail) => new(null, [], detail);
}
