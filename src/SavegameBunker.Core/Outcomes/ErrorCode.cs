namespace SavegameBunker.Core.Outcomes;

/// <summary>
/// The closed set of reasons an operation can fail with. The UI maps each code to a message and
/// formats it with <see cref="OperationError.Arguments"/>; Core never produces user-facing text,
/// so a wording change cannot alter behaviour and a contract can assert on the code instead of
/// parsing prose (the v1 driver had to map messages back to kinds).
/// </summary>
/// <remarks>
/// Every member needs an <see cref="ErrorParametersAttribute"/> and an <c>Error_&lt;Member&gt;</c>
/// string in App's <c>Strings.resx</c> (CONT-04); <c>ResxCoverageTests</c> fails on a member without
/// either and on a text whose format items do not match the declared parameters.
/// </remarks>
public enum ErrorCode
{
    /// <summary>The path template was null, empty or whitespace.</summary>
    [ErrorParameters]
    PathEmpty,

    /// <summary>
    /// A <c>%NAME%</c> token could not be resolved. The first argument is the token. Process
    /// environment variables are deliberately never expanded, so any unknown token lands here.
    /// </summary>
    [ErrorParameters("variable")]
    PathUnresolvedVariable,

    /// <summary>The template expanded to a relative path and no base directory was given. The first argument is the template.</summary>
    [ErrorParameters("template")]
    PathNotAbsolute,

    /// <summary>The host rejected the expanded path. The first argument is the template; the exception text is in <see cref="OperationError.Detail"/>.</summary>
    [ErrorParameters("template")]
    PathUnusable,

    /// <summary>An archive entry has no name (null or empty).</summary>
    [ErrorParameters]
    ArchiveEntryEmpty,

    /// <summary>
    /// An archive entry name is rooted or drive-relative (<c>/x</c>, <c>\x</c>, <c>C:x</c>, a UNC
    /// share), so it would leave the restore folder. The first argument is the entry name.
    /// </summary>
    [ErrorParameters("entry")]
    ArchiveEntryRooted,

    /// <summary>An archive entry name has a <c>.</c> or <c>..</c> segment. The first argument is the entry name.</summary>
    [ErrorParameters("entry")]
    ArchiveEntryTraversal,

    /// <summary>An archive entry name has an empty segment (<c>a//b</c>). The first argument is the entry name.</summary>
    [ErrorParameters("entry")]
    ArchiveEntryEmptySegment,

    /// <summary>
    /// An archive entry name has a character Windows does not allow in a file name: one of
    /// <c>&lt; &gt; : " | ? *</c>, a control character or an unpaired surrogate. The first argument is the entry name.
    /// </summary>
    [ErrorParameters("entry")]
    ArchiveEntryInvalidCharacter,

    /// <summary>
    /// An archive entry segment is a Windows reserved device name such as <c>CON</c> or
    /// <c>nul.txt</c>. The arguments are the entry name and the segment.
    /// </summary>
    [ErrorParameters("entry", "segment")]
    ArchiveEntryReservedName,

    /// <summary>
    /// An archive entry segment ends in a dot or a space, which Windows silently strips. The
    /// arguments are the entry name and the segment.
    /// </summary>
    [ErrorParameters("entry", "segment")]
    ArchiveEntryTrailingDotOrSpace,

    /// <summary>
    /// Nothing in the save folder could be read, so <c>EnsureBackup</c> wrote no archive (not even an
    /// empty partial one). The first argument is the save folder.
    /// </summary>
    [ErrorParameters("saveFolder")]
    AllUnreadable,

    /// <summary>
    /// A file in the save folder could not be read and the caller does not accept a partial archive
    /// (the restore safety copy, OD20), so the restore stopped before changing anything. The first
    /// argument is the unreadable path.
    /// </summary>
    [ErrorParameters("path")]
    SaveFilesUnreadable,

    /// <summary>
    /// The catalog file is not a catalog: bad JSON, a null root or games list, an entry that is not an
    /// object, or larger than the size limit. The file is left byte for byte alone (CAT-01, D-07).
    /// The first argument is the catalog path as given.
    /// </summary>
    [ErrorParameters("path")]
    CatalogMalformed,

    /// <summary>
    /// The catalog file exists but could not be read (held open, access denied, a folder in its place,
    /// or a path that does not resolve). It is left alone. The first argument is the catalog path.
    /// </summary>
    [ErrorParameters("path")]
    CatalogUnreadable,

    /// <summary>
    /// The catalog's folder is missing or cannot be reached. No folder and no template are created, and
    /// no other catalog is substituted (CAT-02). The first argument is the catalog path.
    /// </summary>
    [ErrorParameters("path")]
    CatalogFolderUnavailable,

    /// <summary>The catalog could not be written (seeded or saved), so nothing changed. The first argument is the catalog path.</summary>
    [ErrorParameters("path")]
    CatalogWriteFailed,
}
