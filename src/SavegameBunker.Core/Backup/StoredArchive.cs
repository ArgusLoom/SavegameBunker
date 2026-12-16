using SavegameBunker.Core.Domain;

namespace SavegameBunker.Core.Backup;

/// <summary>
/// One archive file in a game's archive folder, as the listing sees it. It exists because a hand-renamed
/// <c>.zip</c> has no <see cref="ArchiveName"/> (RESEARCH F4) but is still listed and still restorable
/// (BAK-11), so Phase 5's <c>RestoreRequest</c> must accept this type, not a parsed name.
/// </summary>
/// <remarks>
/// A listing opens no archive, so there is no manifest flag here: whether an archive is v2 is learned by
/// <c>ArchiveStore.ReadManifestAsync</c>. <see cref="TakenAt"/> is what v1 showed (the stamp in the
/// name, otherwise the file's local last-write time); <see cref="Instant"/> is the same moment on the
/// absolute time line.
/// </remarks>
/// <param name="Game">The game whose archive folder holds the file.</param>
/// <param name="FileName">The file name with its extension.</param>
/// <param name="FullPath">The full path as enumerated.</param>
/// <param name="Name">The parsed name, or null for a name this app does not write (a renamed file).</param>
/// <param name="TakenAt">The local wall-clock time: the stamp of a parsed name, otherwise the local last-write time.</param>
/// <param name="Instant">The moment on the absolute time line; the last-write time for a name that does not parse.</param>
/// <param name="Kind">Partial when the name says so; Complete otherwise, including for a renamed file.</param>
/// <param name="IsLegacySafetyCopy">True for a v1 <c>-pre-restore</c> archive.</param>
/// <param name="SizeBytes">The size of the file on disk.</param>
public sealed record StoredArchive(
    GameId Game,
    string FileName,
    string FullPath,
    ArchiveName? Name,
    DateTime TakenAt,
    DateTimeOffset Instant,
    ArchiveKind Kind,
    bool IsLegacySafetyCopy,
    long SizeBytes);
