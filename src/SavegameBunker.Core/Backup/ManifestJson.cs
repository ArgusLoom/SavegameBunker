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
/// <see cref="Result{T}"/> with <see cref="ErrorCode.ArchiveManifestInvalid"/> and the caller never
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

        if (utf8.Length > Manifest.MaxBytes)
        {
            return Refuse(displayPath, "The manifest is larger than the size limit.");
        }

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
            return Refuse(displayPath, "createdUtc is not a UTC time.");
        }

        List<ManifestFile> files = new(dto.Files.Length);
        foreach (ManifestFileDto? file in dto.Files)
        {
            // Nullable annotations are not enforced on the elements of an array of objects.
            if (file is null)
            {
                return Refuse(displayPath, "A file entry is null.");
            }

            if (!IsCanonicalPath(file.Path, directory: false))
            {
                return Refuse(displayPath, "A file path is not a valid archive path.");
            }

            if (file.Length < 0)
            {
                return Refuse(displayPath, "A file has a negative length.");
            }

            if (!IsLowerHex64(file.Sha256))
            {
                return Refuse(displayPath, "A file hash is not 64 lowercase hexadecimal characters.");
            }

            if (!TryParseTime(file.LastWriteUtc, out DateTime written))
            {
                return Refuse(displayPath, "A file time is not a UTC time.");
            }

            files.Add(new ManifestFile(file.Path, file.Length, written, file.Sha256));
        }

        // One spelling per destination: a file and a directory may not collide either, because restore
        // would create both in the same place.
        HashSet<string> seen = new(files.Select(f => f.Path), WindowsPathComparer.Instance);
        if (seen.Count != files.Count)
        {
            return Refuse(displayPath, "Two files share a path.");
        }

        foreach (string directory in dto.EmptyDirectories)
        {
            if (!IsCanonicalPath(directory, directory: true))
            {
                return Refuse(displayPath, "An empty directory path is not a valid archive path.");
            }

            if (!seen.Add(directory))
            {
                return Refuse(displayPath, "Two entries share a path.");
            }
        }

        List<UnreadablePath> skipped = new(dto.Skipped.Length);
        foreach (ManifestSkippedDto? entry in dto.Skipped)
        {
            if (entry is null || !IsCanonicalPath(entry.Path, directory: false) || !TryParseReason(entry.Reason, out UnreadableReason reason))
            {
                return Refuse(displayPath, "A skipped entry is not valid.");
            }

            skipped.Add(new UnreadablePath(entry.Path, reason));
        }

        if (dto.Complete != (skipped.Count == 0))
        {
            return Refuse(displayPath, "The complete flag contradicts the skipped list.");
        }

        foreach (string changed in dto.ChangedWhileRead)
        {
            if (!IsCanonicalPath(changed, directory: false))
            {
                return Refuse(displayPath, "A changed-while-read path is not a valid archive path.");
            }
        }

        return Result.Ok(Manifest.Create(dto.GameId, dto.SaveDirTemplate, created, files, dto.EmptyDirectories, skipped, dto.ChangedWhileRead));
    }

    private static Result<Manifest> Refuse(string displayPath, string reason) =>
        Result.Fail<Manifest>(OperationError.Of(ErrorCode.ArchiveManifestInvalid, displayPath).WithDetail(reason));

    // A directory is validated as a directory, with a trailing separator, but is stored without one.
    private static bool IsCanonicalPath(string path, bool directory)
    {
        Result<ArchiveEntryPath> checkedPath = ArchiveEntryPath.Validate(directory ? path + "/" : path);
        return checkedPath.IsSuccess
            && checkedPath.Value!.IsDirectory == directory
            && (directory ? checkedPath.Value.ZipName[..^1] : checkedPath.Value.ZipName) == path;
    }

    private static bool IsLowerHex64(string value)
    {
        if (value.Length != 64)
        {
            return false;
        }

        foreach (char c in value)
        {
            if (c is not ((>= '0' and <= '9') or (>= 'a' and <= 'f')))
            {
                return false;
            }
        }

        return true;
    }

    // The first instant NTFS can hold (FILETIME zero); File.SetLastWriteTimeUtc throws below it.
    private static readonly DateTime FileTimeFloor = new(1601, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    private static string FormatTime(DateTime utc) => utc.ToString(TimeFormat, CultureInfo.InvariantCulture);

    private static bool TryParseTime(string text, out DateTime utc)
    {
        // "O" keeps the kind: a trailing Z reads as Utc, an offset as Local and no designator as Unspecified.
        // Only a UTC value that formats back to the same text is accepted, so no second spelling exists.
        // A time before 1601 is refused too: the file system cannot hold it, so extraction would throw on it.
        if (DateTime.TryParseExact(text, TimeFormat, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out utc)
            && utc.Kind == DateTimeKind.Utc
            && utc >= FileTimeFloor
            && FormatTime(utc) == text)
        {
            return true;
        }

        utc = default;
        return false;
    }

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
