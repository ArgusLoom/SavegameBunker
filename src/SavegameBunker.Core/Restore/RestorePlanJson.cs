using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using SavegameBunker.Core.Domain;

namespace SavegameBunker.Core.Restore;

/// <summary>
/// The journal as it is written to JSON. A reviewable schema type: the member names below are the file
/// format, camelCase, in this order. Times are <c>"O"</c> round-trip strings.
/// </summary>
internal sealed record RestorePlanDto(
    string Format,
    int Version,
    string RestoreId,
    string CreatedUtc,
    string GameId,
    string DisplayName,
    string SaveFolder,
    string Target,
    string Staging,
    string Old,
    string Trash,
    string ArchivePath,
    string ArchiveTakenAt,
    string? SafetyArchivePath,
    string? BackupRoot,
    bool LiveExistedBefore);

/// <summary>
/// The strict source-generated serializer for <see cref="RestorePlanDto"/>: an unknown member, a missing
/// member, a null where a value is required, comments and trailing commas are all refused, and nothing
/// is written with indentation.
/// </summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    WriteIndented = false,
    UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    RespectNullableAnnotations = true,
    RespectRequiredConstructorParameters = true)]
[JsonSerializable(typeof(RestorePlanDto))]
internal sealed partial class RestorePlanJsonContext : JsonSerializerContext;

/// <summary>What <see cref="RestorePlanJson.Parse"/> found: a plan, or the reason there is none.</summary>
/// <param name="Plan">The plan, or null when the bytes are not a valid journal.</param>
/// <param name="Problem">Why the bytes were refused, naming the journal file; null when <paramref name="Plan"/> is set.</param>
internal readonly record struct JournalRead(RestorePlan? Plan, string? Problem);

/// <summary>
/// Serializes and parses the restore journal (RST-06). The reader treats the bytes as untrusted input:
/// the journal sits in a user-writable folder and may be torn by a crash, stale or hand-made, and
/// recovery acts on what it says, so anything the reader cannot prove is ours is refused and reported as
/// a condition, never as an error code (row RJ of the recovery table).
/// </summary>
/// <remarks>Output is UTF-8 without a byte order mark.</remarks>
internal static class RestorePlanJson
{
    /// <summary>The journal format name.</summary>
    internal const string FormatName = "savegamebunker-restore-journal";

    /// <summary>The only version this reader accepts; a later version is a new reader beside this one.</summary>
    internal const int CurrentVersion = 1;

    /// <summary>The size above which a file is refused without being parsed; a real journal is well under 4 KiB.</summary>
    internal const int MaxBytes = 64 * 1024;

    private const string TimeFormat = "O";

    /// <summary>The journal as UTF-8 JSON bytes without a byte order mark.</summary>
    internal static byte[] Serialize(RestorePlan plan)
    {
        ArgumentNullException.ThrowIfNull(plan);
        if (plan.CreatedUtc.Kind != DateTimeKind.Utc)
        {
            // A local or unspecified time would be written with an offset or none, and the reader would refuse our own file.
            throw new ArgumentException("CreatedUtc must be a UTC time.", nameof(plan));
        }

        var dto = new RestorePlanDto(
            FormatName,
            CurrentVersion,
            plan.RestoreId,
            FormatTime(plan.CreatedUtc),
            plan.Game.Value,
            plan.DisplayName,
            plan.SaveFolder,
            plan.Target,
            plan.Staging,
            plan.Old,
            plan.Trash,
            plan.ArchivePath,
            // The archive's time is a local wall-clock reading (StoredArchive.TakenAt); it is written as it is, with no offset.
            FormatTime(DateTime.SpecifyKind(plan.ArchiveTakenAt, DateTimeKind.Unspecified)),
            plan.SafetyArchivePath,
            plan.BackupRoot,
            plan.LiveExistedBefore);
        return JsonSerializer.SerializeToUtf8Bytes(dto, RestorePlanJsonContext.Default.RestorePlanDto);
    }

    /// <summary>
    /// Parses journal bytes. Never throws for bad input; every refusal is a <see cref="JournalRead"/> with no plan and a
    /// problem that names <paramref name="journalPath"/>.
    /// </summary>
    internal static JournalRead Parse(ReadOnlySpan<byte> utf8, string journalPath)
    {
        ArgumentNullException.ThrowIfNull(journalPath);

        if (utf8.Length > MaxBytes)
        {
            return Refuse(journalPath, "The journal is larger than the size limit.");
        }

        RestorePlanDto? dto;
        try
        {
            dto = JsonSerializer.Deserialize(utf8, RestorePlanJsonContext.Default.RestorePlanDto);
        }
        catch (JsonException ex)
        {
            return Refuse(journalPath, ex.Message);
        }

        if (dto is null)
        {
            return Refuse(journalPath, "The journal is null.");
        }

        if (dto.Format != FormatName)
        {
            return Refuse(journalPath, "The format is not a Savegame Bunker restore journal.");
        }

        if (dto.Version != CurrentVersion)
        {
            return Refuse(journalPath, "The journal version is not supported.");
        }

        if (!IsRestoreId(dto.RestoreId))
        {
            return Refuse(journalPath, "restoreId is not 32 lower-case hexadecimal digits.");
        }

        if (!TryParseTime(dto.CreatedUtc, DateTimeKind.Utc, out DateTime created))
        {
            return Refuse(journalPath, "createdUtc is not a UTC time.");
        }

        if (!TryParseTime(dto.ArchiveTakenAt, DateTimeKind.Unspecified, out DateTime taken))
        {
            return Refuse(journalPath, "archiveTakenAt is not a wall-clock time.");
        }

        GameId? game = GameId.Create(dto.GameId);
        if (game is null)
        {
            return Refuse(journalPath, "gameId is not a valid game id.");
        }

        // Recovery moves and deletes the folders these paths name, so every one must be absolute and the three names must be
        // exactly the ones the target derives (RestorePlan.Create): a name that merely resembles one is not ours.
        string?[] paths = [dto.SaveFolder, dto.Target, dto.ArchivePath, dto.SafetyArchivePath, dto.BackupRoot];
        if (paths.Any(path => path is not null && !Path.IsPathFullyQualified(path)))
        {
            return Refuse(journalPath, "A path is not absolute.");
        }

        // A trailing separator would put the derived names inside the target.
        if (Path.EndsInDirectorySeparator(dto.Target))
        {
            return Refuse(journalPath, "target ends in a separator.");
        }

        if (dto.Staging != dto.Target + RestorePlan.StagingMarker + dto.RestoreId
            || dto.Old != dto.Target + RestorePlan.OldMarker + dto.RestoreId
            || dto.Trash != dto.Target + RestorePlan.TrashMarker + dto.RestoreId)
        {
            return Refuse(journalPath, "A folder name is not the target plus its marker and the restore id.");
        }

        // A safety archive protects a live folder; one for a folder that did not exist is a journal this engine never writes.
        if (!dto.LiveExistedBefore && dto.SafetyArchivePath is not null)
        {
            return Refuse(journalPath, "A safety archive is recorded for a save folder that did not exist.");
        }

        return new JournalRead(
            new RestorePlan(
                dto.RestoreId,
                game,
                dto.DisplayName,
                created,
                dto.SaveFolder,
                dto.Target,
                dto.Staging,
                dto.Old,
                dto.Trash,
                dto.ArchivePath,
                taken,
                dto.SafetyArchivePath,
                dto.BackupRoot,
                dto.LiveExistedBefore),
            null);
    }

    private static bool IsRestoreId(string value) =>
        value.Length == 32 && value.All(c => c is (>= '0' and <= '9') or (>= 'a' and <= 'f'));

    private static JournalRead Refuse(string journalPath, string reason) => new(null, $"{journalPath}: {reason}");

    private static string FormatTime(DateTime time) => time.ToString(TimeFormat, CultureInfo.InvariantCulture);

    // Only a time of the expected kind that formats back to the same text is accepted, so no second spelling exists.
    private static bool TryParseTime(string text, DateTimeKind kind, out DateTime time)
    {
        if (DateTime.TryParseExact(text, TimeFormat, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out time)
            && time.Kind == kind
            && FormatTime(time) == text)
        {
            return true;
        }

        time = default;
        return false;
    }
}
