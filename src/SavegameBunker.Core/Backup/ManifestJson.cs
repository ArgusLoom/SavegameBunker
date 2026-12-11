using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using SavegameBunker.Core.Outcomes;
using SavegameBunker.Core.Paths;

namespace SavegameBunker.Core.Backup;

/// <summary>
/// The manifest as it is written to JSON. A reviewable schema type: the member names below are the
/// file format, camelCase, in this order. Times are <c>"O"</c> round-trip strings ending in <c>Z</c>.
/// </summary>
internal sealed record ManifestDto(
    string Format,
    int Version,
    string GameId,
    string SaveDirTemplate,
    string CreatedUtc,
    bool Complete,
    ManifestFileDto[] Files,
    string[] EmptyDirectories,
    ManifestSkippedDto[] Skipped,
    string[] ChangedWhileRead);

/// <summary>One file entry of <see cref="ManifestDto"/>.</summary>
internal sealed record ManifestFileDto(string Path, long Length, string LastWriteUtc, string Sha256);

/// <summary>One skipped entry of <see cref="ManifestDto"/>; <c>reason</c> is a name from <see cref="UnreadableReason"/> in camelCase.</summary>
internal sealed record ManifestSkippedDto(string Path, string Reason);

/// <summary>
/// The strict source-generated serializer for <see cref="ManifestDto"/>: an unknown member, a missing
/// member, a null where a value is required, comments and trailing commas are all refused (C1), and
/// nothing is written with indentation, so equal manifests give equal bytes (BAK-01).
/// </summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    WriteIndented = false,
    UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    RespectNullableAnnotations = true,
    RespectRequiredConstructorParameters = true)]
[JsonSerializable(typeof(ManifestDto))]
internal sealed partial class ManifestJsonContext : JsonSerializerContext;

/// <summary>
/// Serializes and parses the v2 manifest (BAK-01, C1). The parser treats the bytes as untrusted input:
/// an archive can come from another machine or a hand edit, so every refusal is a failed
/// <see cref="Result{T}"/> with <c>ArchiveManifestInvalid</c> and the caller never
/// falls back to reading the archive as a legacy one (T-04-05).
/// </summary>
/// <remarks>
/// Output is UTF-8 without a byte order mark. Every path must be the canonical archive spelling that
/// <see cref="ArchiveEntryPath.ZipName"/> gives (forward slashes), so reading and writing again can
/// never change a byte; a path spelled with a backslash is refused rather than silently rewritten.
/// </remarks>
public static class ManifestJson
{
    private const string TimeFormat = "O";

    // Task 2 and 3 of plan 04-02 swap this placeholder for the real code in the same plan.
    private const ErrorCode InvalidCode = ErrorCode.ArchiveEntryEmpty;

    /// <summary>The manifest as UTF-8 JSON bytes without a byte order mark; equal manifests give equal bytes.</summary>
    public static byte[] Serialize(Manifest manifest)
    {
        ArgumentNullException.ThrowIfNull(manifest);

        var dto = new ManifestDto(
            manifest.Format,
            manifest.Version,
            manifest.GameId,
            manifest.SaveDirTemplate,
            FormatTime(manifest.CreatedUtc),
            manifest.IsComplete,
            [.. manifest.Files.Select(f => new ManifestFileDto(f.Path, f.Length, FormatTime(f.LastWriteUtc), f.Sha256))],
            [.. manifest.EmptyDirectories],
            [.. manifest.Skipped.Select(s => new ManifestSkippedDto(s.RelativePath, ReasonName(s.Reason)))],
            [.. manifest.ChangedWhileRead]);
        return JsonSerializer.SerializeToUtf8Bytes(dto, ManifestJsonContext.Default.ManifestDto);
    }

    /// <summary>
    /// Parses manifest bytes. Never throws for bad input; every refusal is a failed result that names
    /// <paramref name="displayPath"/> (the archive, for the message) and keeps the reason in
    /// <see cref="OperationError.Detail"/>.
    /// </summary>
    public static Result<Manifest> Parse(ReadOnlySpan<byte> utf8, string displayPath)
    {
        ArgumentNullException.ThrowIfNull(displayPath);

        ManifestDto? dto;
        try
        {
            dto = JsonSerializer.Deserialize(utf8, ManifestJsonContext.Default.ManifestDto);
        }
        catch (JsonException ex)
        {
            return Refuse(displayPath, ex.Message);
        }

        if (dto is null)
        {
            return Refuse(displayPath, "The manifest is null.");
        }

        if (dto.Format != Manifest.FormatName)
        {
            return Refuse(displayPath, "The format is not a Savegame Bunker manifest.");
        }

        if (dto.Version != Manifest.CurrentVersion)
        {
            return Refuse(displayPath, "The manifest version is not supported.");
        }

        if (!TryParseTime(dto.CreatedUtc, out DateTime created))
        {
            return Refuse(displayPath, "createdUtc is not a time.");
        }

        List<ManifestFile> files = new(dto.Files.Length);
        foreach (ManifestFileDto file in dto.Files)
        {
            if (!TryParseTime(file.LastWriteUtc, out DateTime written))
            {
                return Refuse(displayPath, "A file time is not a time.");
            }

            files.Add(new ManifestFile(file.Path, file.Length, written, file.Sha256));
        }

        List<UnreadablePath> skipped = new(dto.Skipped.Length);
        foreach (ManifestSkippedDto entry in dto.Skipped)
        {
            if (!TryParseReason(entry.Reason, out UnreadableReason reason))
            {
                return Refuse(displayPath, "A skipped entry is not valid.");
            }

            skipped.Add(new UnreadablePath(entry.Path, reason));
        }

        return Result.Ok(Manifest.Create(dto.GameId, dto.SaveDirTemplate, created, files, dto.EmptyDirectories, skipped, dto.ChangedWhileRead));
    }

    private static Result<Manifest> Refuse(string displayPath, string reason) =>
        Result.Fail<Manifest>(OperationError.Of(InvalidCode, displayPath).WithDetail(reason));

    private static string FormatTime(DateTime utc) => utc.ToString(TimeFormat, CultureInfo.InvariantCulture);

    private static bool TryParseTime(string text, out DateTime utc) =>
        DateTime.TryParseExact(text, TimeFormat, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out utc);

    private static string ReasonName(UnreadableReason reason) => reason switch
    {
        UnreadableReason.AccessDenied => "accessDenied",
        UnreadableReason.SharingViolation => "sharingViolation",
        UnreadableReason.CloudUnavailable => "cloudUnavailable",
        _ => "other",
    };

    private static bool TryParseReason(string name, out UnreadableReason reason)
    {
        switch (name)
        {
            case "accessDenied":
                reason = UnreadableReason.AccessDenied;
                return true;
            case "sharingViolation":
                reason = UnreadableReason.SharingViolation;
                return true;
            case "cloudUnavailable":
                reason = UnreadableReason.CloudUnavailable;
                return true;
            case "other":
                reason = UnreadableReason.Other;
                return true;
            default:
                reason = default;
                return false;
        }
    }
}
