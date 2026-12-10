# Domain Pitfalls

**Domain:** Windows game-save backup/restore (WPF, .NET 10), v2.0 rebuild: ZIP + manifest + per-file SHA-256,
skip-if-unchanged, journaled restore swap, overlap rule, single instance, Core on net10.0 tested on Linux,
acceptance suite driving V1Driver and V2Driver side by side
**Researched:** 2026-12-07
**Overall confidence:** MEDIUM-HIGH. Items tagged HIGH were checked against Microsoft docs or the dotnet/runtime
source in this session, or against v1 code at `v1.0.2`. MEDIUM items are established Windows/.NET behaviour that was
not re-verified here. LOW items need a 1-hour spike on a real Windows machine before the phase plan relies on them.

**Scope rule:** `MILESTONE-CONTEXT.md` §8 lists what four external reviews already found (journal location and flush,
recovery state table, manifest validation basics, overlap re-check before every action, method-level API bans need
failing fixtures, V1Driver must not read message text, `-pre-restore` removal, and so on). None of that is repeated.
Every item below is something those reviews did not name, or a way a locked decision fails in implementation.

## Phase research flags (for the roadmap)

| Phase | Needs deeper research or a spike before planning? | Why |
|-------|---------------------------------------------------|-----|
| 1 Knowledge capture | Standard, except xUnit version choice (P-08) and fixture hygiene (P-16, M-03) | Decide dynamic-skip mechanism before the first driver test exists |
| 2 Skeleton and contracts | **Yes, plan review already scheduled.** Add: path-name rules (P-02), ban-list completeness (P-13), TimeProvider ban list (P-12), cancellation contract (P-18), progress contract (P-17) | These are the cross-cutting shapes that cannot be retrofitted |
| 3 Catalog | **Yes, spike:** `GetFinalPathNameByHandle` behaviour on junction, symlink, `subst`, SMB loopback, unlettered volume (P-06); mutex ACL under elevation (P-14) | Documented behaviour has holes; only a Windows run settles them |
| 4 Backup and status | **Yes:** manifest-from-bytes (P-01), symmetric name validation (P-03), OneDrive hashing cost (P-10), archive naming/time (P-11) | Wrong manifest semantics make good archives unrestorable |
| 5 Restore | **Yes, plan review already scheduled.** Add: swap mechanics and retry classifier (P-04), link target swap (P-05), Partial litter (P-09), durability order (P-07) | Destructive step; most Windows-specific behaviour lives here |
| 6 Design | Standard | Decide DataGrid vs list control with P-21 in hand |
| 7 App shell | Standard, with P-17, P-21 as test checklist | |
| 8 Remaining UI | Standard | |
| 9 Cutover | Standard | Check the pending-skip gate (P-08) is green and wired into CI |

## Critical Pitfalls

### P-01: Manifest built from walk metadata instead of the bytes actually packed

**What goes wrong:** The manifest records `length` and `lastWrite` from the directory walk, but the archive entry holds
whatever the file contained when it was read. For a file the game still has open, NTFS reports stale size and
last-write time through directory enumeration. The manifest then says 1024 bytes while the entry holds 1030 (or the
file grew between walk and read). The verifier or the C1 exact-membership check rejects an archive that is perfectly
good, and restore refuses to use the user's only backup.

**Why it happens:** `Snapshot` (C2) is described as walk output, and the manifest as "the Snapshot of what went into
the archive". It is natural to serialize the walk's `Snapshot` and use the packing loop only to add the hash. NTFS
copies size and times into the directory entry only when the last handle to the file object closes (Raymond Chen,
"Why is the file size reported incorrectly for files that are still being written to?"; MS "File Times":
timestamps are only guaranteed correct once the writing handle closes). v1 never recorded lengths in the archive, so
it never met this: `ArchiveSaveDir` (BackupService.cs:843-916) uses the walk length only as a progress ceiling.

**How to avoid:**
- The manifest entry is produced by the *packing pass*: `length` = number of bytes read from the source stream and
  written into the entry; `sha256` = hash of exactly those bytes (tee the same buffer into both, as v1 already does);
  `lastWrite` = stat of the *open handle* after EOF, or a re-stat after close.
- If length-at-open, length-at-EOF or last-write changed during the read, record the file and add a
  "changed while reading" warning kind. Do not fail the backup; SPEC already says hashes do not give a consistent
  snapshot of a running game.
- Walk metadata is a hint only: status compare (C2 provisional level), progress denominator.
- Skip-if-unchanged pass 1 (hash for equality) and the pack pass are two reads. The manifest must come from pass 2,
  never from pass 1.
- Add a verifier test: an archive whose manifest comes from a stale walk (fake the walk length) must still verify.

**Warning signs:** Verifier or membership failures that appear only when a game is running; "archive does not match
its manifest" on a backup taken seconds ago; a manifest builder that takes a `Snapshot` argument.

**Phase to address:** Phase 4 (writer, verifier). Contract in Phase 2: `ArchiveWriter` returns the manifest, it does
not accept one. **Confidence:** HIGH (MS docs + v1 code).

---

### P-02: Entry-name safety: `ExtractToDirectory`, device names, streams, drive-relative names, trailing dots

**What goes wrong:** An archive is restored with names different from the ones in the manifest, or data is written
somewhere other than the staging folder, or silently discarded.
- `ZipFile.ExtractToDirectory` on Windows *rewrites* control characters and `"*:<>?|` to `_` in entry names (MS
  zip-tar best practices). v1's restore uses it (RestoreService.cs:144). A v2 membership check against the manifest
  then sees a payload name that no longer exists on disk, or two entries (`a:b`, `a_b`) collapse to one file.
- Its containment check is documented as best effort. A pre-existing junction in the destination chain redirects
  writes. The per-entry APIs (`ExtractToFile`, `Open`) do no validation at all.
- Reserved device names. An entry `NUL`, `CON`, `COM1`, `LPT1` or `NUL.txt` extracts "successfully" to the device
  (data discarded or sent to the console), not to a file. Hash-the-stream-while-extracting passes; the file is simply
  not there. (MEDIUM: long-standing Win32 path normalisation; verify on windows-latest.)
- A colon in a name (`save.dat:evil`) writes an NTFS alternate data stream. A drive-relative name (`C:foo`) is
  "rooted" for `Path.Combine`, which then discards the destination. A backslash is a separator on Windows and a
  literal character on Linux, so the same archive means different trees on the two CI legs.
- Trailing dots and spaces are stripped by Win32 normalisation: `a.` and `a` become one file, so the C1 uniqueness
  check passes and one entry overwrites the other.
- Duplicate entry names (ZIP allows them, even byte-identical) pass a set-based manifest comparison, both write to
  the same path, the second wins.

**Why it happens:** C1 names the checks ("unique destination paths", "exact membership", "zip-slip stays") but not
the Windows name rules, and "extraction counts as one call" (D3) invites wrapping `ZipFile.ExtractToDirectory`.

**How to avoid:**
- One portable validator in Core, no `Path.GetInvalidFileNameChars()` (on Linux it only rejects `/` and NUL, so a
  Linux CI run would pass names Windows rejects): `ArchiveEntryPath.TryParse(string)`. Split on `/` only. Reject: any
  `\`, any `:`, any of `*?"<>|`, control characters, empty segments (except the trailing `/` of a directory entry),
  `.` and `..`, a segment ending in space or dot, reserved device names with or without extension
  (CON, PRN, AUX, NUL, COM0-9, LPT0-9, including the superscript digit variants), unpaired surrogates, and
  over-long segments.
- Do not call `ZipFile.ExtractToDirectory` or `ZipFileExtensions.ExtractToFile`. The seam's single `Extract` call
  opens each entry with `entry.Open()`, writes with `FileMode.CreateNew`, tees SHA-256, counts bytes against both
  the manifest length and the v1 size cap, and sets mtime from the manifest. `CreateNew` makes an alias or a
  duplicate fail loudly instead of overwriting.
- Count entries as a multiset: payload entry count must equal manifest count, duplicates in the payload fail closed.
- Containment check on the *fresh staging directory the app just created*; verify it is not itself a link.
- Property-test the validator: round-trip every name the walk can produce through writer then validator on both
  OSes; a names corpus file (CON, `a.`, `a `, `C:x`, `..\x`, `x\..\..\y`, `a:b`, NFC/NFD pairs) is checked in under
  W3.

**Warning signs:** `ZipFile.ExtractToDirectory` or `ExtractToFile` anywhere in Core; `Path.GetInvalidFileNameChars`
in Core; an extraction test that only uses ASCII letters; `Path.Combine(dest, entry.FullName)` without a prior
segment check.

**Phase to address:** Phase 2 (validator type next to `GameId`/`ArchiveName`, and the BannedSymbols entries),
Phase 4 (writer uses it), Phase 5 (extract). **Confidence:** HIGH for sanitisation and best-effort containment
(MS docs), MEDIUM for device-name behaviour.

---

### P-03: The writer produces an archive the restorer refuses

**What goes wrong:** Restore validates names and uniqueness (C1) but backup does not apply the same rules to the live
folder. A save folder holding `Save.dat` and `save.dat` (possible on a case-sensitive directory, or an NFC/NFD name
pair), or a name the validator rejects, produces a v2 archive that v2 itself fails closed on. The user's only backup
cannot be restored through the app; v1 would have extracted it.

Related correction to a locked decision: C1 says uniqueness is compared "as Windows does (case-insensitive, after
Unicode NFC normalization)". Windows does *not* NFC-normalize: NTFS stores `é` (U+00E9) and `e`+U+0301 as two
different names, and its case folding is its own `$UpCase` table. NFC folding is a deliberately conservative
superset, which is fine for refusing overwrites but makes the writer-side check mandatory.

**How to avoid:**
- Backup runs the *same* `ArchiveEntryPath` + collision comparer over the live Snapshot before writing. A file whose
  name is not representable, or that collides with another under the comparer, goes into `skippedPaths` with a
  reason code (so the archive is `-partial`, restore refuses to treat it as complete) instead of poisoning the
  archive.
- Define the comparer once: `NFC` then `StringComparison.OrdinalIgnoreCase` (never `ToLower()`, never culture
  comparers). Tests on Linux use it too (the C1 text already says so).
- Writer round-trip test (Phase 4): for every fixture in the names corpus, `backup -> validate -> restore plan`
  must either succeed or yield a `-partial` archive naming the file. Never "backup OK, restore refused".

**Warning signs:** Validation code that exists only on the restore side; a restore-refusal message for an archive
created minutes earlier by the same version.

**Phase to address:** Phase 4, with the shared validator from Phase 2. **Confidence:** HIGH (design logic; NTFS
behaviour MEDIUM).

---

### P-04: Directory swap mechanics: what `Directory.Move` and recursive delete really do

**What goes wrong:** The four-step swap behaves differently from the plan on real systems.
- **Cross-volume.** On Windows `Directory.Move` throws `IOException` ("source and destination must have identical
  roots") before calling the OS when the path roots differ; there is no copy-and-delete fallback (dotnet/runtime
  `FileSystem.Windows.cs`, checked). Staging and aside must be siblings of the same directory. The roots also differ
  when one path is `D:\x` and the other `\\?\D:\x` or a `subst` form, so build all three paths from one resolved
  base string (see P-05).
- **Existing target.** The destination existing is `ERROR_ALREADY_EXISTS` -> `IOException`. On Linux the OS rename
  replaces an *empty* destination directory, so a "game recreated the save folder mid-swap" test passes or fails
  depending on the runner. Do not rely on real-FS behaviour for the D2 live+old+new state; inject it through the
  fault-injection wrapper.
- **Retry classifier misses.** D5 retries "on a sharing violation only". In .NET, a directory-move failure with
  `ERROR_ACCESS_DENIED` is thrown as `IOException` with the source path (not `UnauthorizedAccessException`), and
  `ERROR_SHARING_VIOLATION` falls through to the generic mapping. Which code Windows returns for "a process has a
  file open inside this folder" varies by who holds the handle. Classifying by exception type, or by one HResult,
  either never retries or retries real permission errors.
- **Recursive delete cannot remove read-only files.** The .NET Windows implementation calls `DeleteFile` per file and
  does not clear `FILE_ATTRIBUTE_READONLY` (source checked; v1 already hit a sibling problem, dotnet/runtime#27958,
  RestoreService.cs:170). Game saves and `desktop.ini` are often read-only/hidden/system. The post-swap cleanup of
  the aside folder then fails every time, and the "live + old" state shows up as an interrupted restore at each start.
- **New folder is a new object.** The swapped-in directory inherits the *parent's* ACL, not the old folder's, and
  loses compression/EFS flags and any OneDrive/Dropbox sync identity (sync clients see a delete plus a create and
  may upload the whole staging and aside folders on the way).
- **Sibling creation needs write access to the parent**, which a save folder directly inside a protected directory
  does not give. Failure happens before anything changed, but the message must say so.

**How to avoid:**
- Phase 5 fixture on windows-latest that *records* the HResult for: (a) open `FileStream` inside the folder,
  (b) a child process with its cwd inside, (c) ACL deny on parent. Key the classifier on the recorded
  `HResult & 0xFFFF` values; put 5 and 32/33 in the bounded retry set for directory moves, since they are not
  distinguishable without a handle query and the retry is capped.
- Seam `DeleteDirectory` clears read-only/hidden/system attributes bottom-up before deleting, and never follows
  reparse points. Fixtures: read-only file, hidden+system file, junction inside the aside folder.
- A failed *post-swap cleanup* is `Succeeded with a leftover`, never a failed restore. Decide in the Phase 5 state
  table whether `live + old` after a completed swap is cleaned silently at next start (the old saves are
  verified in the safety archive) or prompts; the milestone's "never a silent action on user data" argues for a
  prompt, but a prompt for harmless cleanup at every start trains users to click through.
- SPEC limit: restore into a synced folder (OneDrive Known Folder Move is the explicit `%DOCUMENTS%` case) causes
  sync churn and, if the sync client races, conflict copies. Say so.

**Warning signs:** `catch (IOException) when (HResult == 32)` as the only retry; a restore test suite whose "folder
in use" case is simulated by a mock only; a cleanup helper that is just `Directory.Delete(path, true)`.

**Phase to address:** Phase 5. Retry classifier contract in Phase 2 (`IFileOperations` documents which errors are
transient). **Confidence:** HIGH for cross-volume, existing target, read-only delete (source and MS docs); MEDIUM
for the access-denied/sharing split (must be measured).

---

### P-05: Link-target swap: resolving once is necessary but not sufficient

**What goes wrong (D5):** The plan resolves a junction or symlink save folder once and swaps at its target. Cases
that break it:
- **Dangling link.** The target is offline (unplugged drive, deleted folder). `Directory.Exists` returns `false`
  (it also returns `false` on access denied and on network errors), the code concludes "folder is provably
  missing -> `NothingToProtect`", and the swap then does `Directory.Move(staging, linkPath)` against a path that
  exists as a reparse point. "Provably missing" must mean `ERROR_FILE_NOT_FOUND`/`ERROR_PATH_NOT_FOUND` on the *link
  path and every ancestor*, not `Exists == false`.
- **Chains and relative symlinks.** `FileSystemInfo.LinkTarget` returns the raw, possibly relative, first hop;
  `ResolveLinkTarget(returnFinalTarget: true)` handles chains but not links in *ancestors*, `subst`, or 8.3 names.
- **Link in an ancestor, not at the leaf.** Documents redirected by Known Folder Move, `C:\Users\x\Documents\My
  Games` being a junction: the leaf is a normal folder, so the "is it a link?" test on the leaf passes and the
  swap runs on the unresolved path, with the aside folder beside it on whatever volume the junction points to.
- **Link target is a volume root or a mount point.** No sibling exists (`D:\` has no parent).
- **Mutation call receives the link path.** One refactor later, `RestorePlan` carries both strings and a step uses
  the wrong one; the junction is replaced by a real folder (this is exactly v1's bug at RestoreService.cs:180,199).
- **Retarget between resolve and swap** (a launcher recreating the link). TOCTOU; unavoidable but must be
  detectable.

**How to avoid:**
- Resolve with `GetFinalPathNameByHandle` on a handle opened *following* reparse points (no
  `FILE_FLAG_OPEN_REPARSE_POINT`), so ancestors, chains, `subst` and short names all resolve in one call (P-06).
  Store only that resolved, de-prefixed path in `RestorePlan`; keep the original path as a display string in a
  differently typed field.
- Make the wrong call a compile error: the plan's mutating steps take a `ResolvedFolder` type that only the
  resolver can construct; a unit test asserts no `IFileOperations` call in the fault-injection log ever receives the
  original link path.
- Re-resolve immediately before the move-aside step and compare to the plan; mismatch aborts before any change.
- Volume root or unresolvable target: stop with a message, never guess a sibling.
- Fixtures (Windows only, skip with reason elsewhere): leaf junction, leaf directory symlink (needs Developer Mode
  or elevation; skip, do not fail), junction in ancestor, dangling junction, link to a different volume if the
  runner has one, chain of two links.

**Warning signs:** `Directory.Exists(saveDir)` as the "is there anything to protect" test; one `string` field for
both paths; no dangling-link test.

**Phase to address:** Phase 3 (resolver contract, shared with F1), Phase 5 (swap and fixtures). **Confidence:** HIGH
(`Directory.Exists` semantics, MS docs for resolution), MEDIUM (privilege requirements for symlinks).

---

### P-06: Overlap resolution with `GetFinalPathNameByHandle`: contract details and hangs

**What goes wrong:** F1 compares resolved paths. The API has several documented and undocumented edges.
- **Needs the right open.** A directory handle needs `CreateFile` with `FILE_FLAG_BACKUP_SEMANTICS`; access `0`; share
  `READ|WRITE|DELETE` (a restrictive share mode makes the check itself break other programs or fail against a game).
  `File.OpenHandle` on a directory does not work.
- **Buffer contract.** On success the return value *excludes* the NUL; on "too small" it *includes* it. Off-by-one
  loops are a classic source of truncated or garbage paths.
- **Form mismatch.** `VOLUME_NAME_DOS` returns `\\?\C:\...` or `\\?\UNC\server\share\...`. The user-typed side is
  `C:\...`. Strip the prefix identically on both sides before comparing, or `C:\x` never equals `\\?\C:\x`.
- **SMB.** With the default normalised form, the call walks each component and fails with `ERROR_ACCESS_DENIED` if
  the user lacks access to *any parent* (MS docs). A share where the user only has rights below the share root
  would fail closed forever. Fall back to `FILE_NAME_OPENED` on that error.
- **No drive letter.** `VOLUME_NAME_DOS` returns `ERROR_PATH_NOT_FOUND` for a volume without a letter (folder mount,
  some third-party drivers); `VOLUME_NAME_GUID` is unavailable for network shares; only `VOLUME_NAME_NT` always
  works (MS docs). Comparing in NT form is the robust equality key; store DOS form for use.
- **Segment boundaries.** `D:\Backup` is not inside `D:\Backups`; `C:\` already ends in a separator. A raw
  `StartsWith` is wrong in both directions.
- **Not-yet-existing paths.** "Nearest existing ancestor" must walk using error codes (not found vs denied vs
  network down), not `Directory.Exists`, and must `GetFullPath` first so `..` and trailing separators are gone.
- **Unreachable network path.** `CreateFile` on a dead SMB share blocks for tens of seconds and cannot be cancelled
  through the token. The check runs at catalog load for every game plus the backup root: one offline NAS freezes
  startup, against the 1-second target in §5. v1 already has this class of bug (`DriveHints` reading
  `IsReady` on network drives, CONCERNS.md).
- **Two names for one share** (`\\nas\x`, `\\192.168.1.5\x`, FQDN, DFS) compare unequal, so overlap goes unseen.
- **Case.** `OrdinalIgnoreCase` is right for NTFS defaults, wrong for per-directory case-sensitive folders (WSL
  `fsutil file setCaseSensitiveInfo`); accept as a documented limit.

**How to avoid:**
- Tri-state result: `Overlap`, `Disjoint`, `Unknown(reason)`. Catalog load never blocks or refuses on `Unknown`
  (offline backup root is normal); a pre-action check on `Unknown` refuses that action with the reason.
- Run resolution off the UI thread with a per-path time limit (`Task.WhenAny` plus abandon; the leaked thread ends
  when the OS times out), and cache `Unknown(unreachable)` per volume root for the session so 100 games on one
  dead share cost one wait.
- Split the code: pure comparison on already-resolved strings lives in Core (tested on Linux, including
  `\\?\UNC\` forms and segment-boundary cases); the P/Invoke adapter lives in App behind a Core interface and is
  tested on Windows only. Windows fixtures that need no admin: junction, `subst X: path`, directory symlink
  (skip without privilege), SMB loopback via `\\localhost\C$` on windows-latest (exercises the ACCESS_DENIED
  fallback), a path under a nonexistent subfolder, a trailing-separator and `..` variant. Short-name fixture skips
  with a reason if 8.3 names are disabled on the volume.
- Spike first (Phase 3 plan step 0): confirm `subst` and mapped-drive resolution on the real runner; the plan states
  both resolve, but the docs only guarantee symlink resolution. Mark the finding in the wiki.

**Warning signs:** `Directory.Exists` in the ancestor walk; `StartsWith` without a separator; any call to the
resolver from a constructor or a UI-thread handler; a startup that is slow only on the machine with a NAS.

**Phase to address:** Phase 3 (F1), re-used by Phase 5 (P-05) and Phase 7 (guided fix). **Confidence:** HIGH for
the documented items (MS Learn), LOW-MEDIUM for `subst`/mapped-drive behaviour and DFS (spike).

---

### P-07: Durability claims: what `Flush(true)` covers, and what renames do

**What goes wrong:** The text promises "flushed to disk" and "covered as far as the filesystem persists flushed data
and renames", but the code flushes the wrong object or in the wrong order.
- `ZipArchive` disposal writes the central directory and disposes the underlying stream (unless `leaveOpen`). If the
  code calls `fs.Flush(true)` before disposing the archive, the central directory is not yet written; if the archive
  owns the stream, there is no point left at which to call it. v1 uses `ZipFile.Open(...)`, so v1 never flushed to
  media.
- Verification by reopening reads the page cache, not the disk. "Verified" means "readable as written", not
  "durable".
- NTFS journals metadata, not file data: a rename can survive power loss while the file data does not. Order must be
  write -> `Flush(true)` -> close -> rename, never rename-then-flush.
- No .NET API flushes a directory entry. `MOVEFILE_WRITE_THROUGH` is documented to guarantee flushing only for a
  move performed as copy-and-delete, so it is not a substitute for same-volume rename durability (MEDIUM).
- exFAT/FAT32 have no metadata journal. After power loss the archive rename, the journal file and the swap's
  renames can be partially applied; the backup volume is the one most likely to be exFAT. "Truth is the disk" (D2)
  copes with *missing* folders, but a half-written directory entry can make a folder unreadable instead.
- A "Quick removal" external drive has write caching off, so flush matters less there; internal and
  "Better performance" drives are the ones at risk. Not worth surfacing in UI, worth a SPEC line.
- The journal itself (written once, flushed): a crash mid-write leaves a torn file at its final name. Since the
  flush precedes the first mutation, a torn journal implies *no mutation happened*, but only if the journal is
  written to a temp name, flushed, then renamed (or carries length and checksum). Recovery must classify "torn
  journal" as "nothing started", never as "unknown state".

**How to avoid:**
- One helper in the seam: `WriteFileDurably(path, writer)` = create temp in same directory, write, `Flush(true)`,
  dispose, then rename. `ArchiveWriter` opens `new ZipArchive(fs, Create, leaveOpen: true)`, disposes the archive,
  calls `fs.Flush(true)`, disposes `fs`, and only then reaches the rename.
- Crash-point tests (D3) cover call order but not durability; add one structural test: in the recorded
  call log of a backup, `Flush(durable)` precedes every `Move` that publishes a file.
- State the limit in SPEC exactly as D2 does, and add: directory-entry durability is not forced.

**Warning signs:** `ZipFile.Open(..., Create)` or `ZipFile.CreateFromDirectory` in the writer; `Flush(true)` inside a
`using` that disposes after it; a journal written straight to its final name.

**Phase to address:** Phase 4 (archive publish), Phase 5 (journal), Phase 3 (catalog write, same helper).
**Confidence:** MEDIUM-HIGH.

---

### P-08: "Pending" skips can hide a missing slice, and xUnit v2 has no runtime skip

**What goes wrong:** The test status rule needs a test to *skip at runtime* when `V2Driver` reports "not
implemented". The repo's test project is xUnit 2.9.3, which cannot skip dynamically; `[Fact(Skip=...)]` is static.
Teams then (a) add `Xunit.SkippableFact`, or (b) have the driver throw and let the test fail (breaking the "failed
is never acceptable" rule), or (c) return early and report a pass. Skipped tests show green in CI. Nothing stops a
slice from being "complete" with 40 tests still pending.

**How to avoid:**
- Decide in Phase 1: the acceptance project uses `xunit.v3` (`Assert.Skip`, `Assert.SkipWhen`, `Assert.SkipUnless`
  are built in), or xUnit v2 plus the test-only `Xunit.SkippableFact`. Both fit the "test-only packages are the
  exception" rule. Keep one framework per solution to avoid two runners; if the Core/App test projects stay on v2,
  say so deliberately.
- Standardise the skip reason prefix, e.g. `PENDING:<slice>` vs `DECISION:<id>` vs `ENV:<reason>`.
- Gate script in CI (Phase 2): parse the TRX/JUnit output and fail when the count of `PENDING:` skips exceeds the
  value for the current phase exit (zero for finished slices, zero overall at phase 5). A skip is otherwise green.
- The same gate fails on a skip reason that is none of the three prefixes, so a stray `[Fact(Skip="TODO")]` cannot
  hide.

**Warning signs:** The CI summary says "0 failed" for a driver whose operations are all `NotImplemented`; skipped
count never changes between phases; a driver that returns a default outcome for unimplemented calls.

**Phase to address:** Phase 1 (framework choice, reason vocabulary), Phase 2 (gate script and `V2Driver` skeleton),
every phase exit. **Confidence:** HIGH (xUnit docs).

---

## Moderate Pitfalls

### P-09: Open and locked files: share mode, transient locks on reads, and "Partial" litter

**What goes wrong:**
- v1 opens sources with `File.OpenRead` (BackupService.cs:865), i.e. `FileShare.Read`. That request conflicts with
  any existing *writer* handle, so a game that holds a save open for writing yields a sharing violation even if
  the game's own share mode would allow reading. Copying v1's loop into the new writer keeps the problem.
- D5 retries only moves and deletes. Antivirus and the indexer also open freshly written save files; a read that hits
  that window is classed unreadable, the archive becomes `-partial`, and because C4 stops restore on `Partial`, a
  transient lock blocks the restore.
- Every restore attempt against a save with a locked file writes *another* archive (`-partial`, possibly gigabytes)
  before stopping, and "restore never deletes an archive". A user who retries three times has three partial
  archives.
- Equality hashing (pass 1) opens every file; an exclusive-lock file is discovered there, not at pack time.

**How to avoid:**
- Open with `new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete,
  bufferSize, FileOptions.SequentialScan)`. Exclusive locks still fail; that is correct and is reported per file.
- Apply the same bounded transient-error retry to the *open for read* (3 tries, short delay) as to moves.
- In the restore path, run the equality/readability pass first and stop *before writing* when any file is
  unreadable, naming the file. `EnsureBackup` already distinguishes `Partial`; the caller (restore) need not let it
  write one. This is a phase-5 design question the plan should answer explicitly, since writing a partial archive
  that can never serve as the safety copy is pure cost.
- Message copy: "close the game first" plus the file name, not "backup failed".

**Warning signs:** `File.OpenRead` in Core; restore tests that only cover "locked at move-aside time"; archive folder
growing by `-partial` files after a refused restore.

**Phase to address:** Phase 4 (open mode, retry), Phase 5 (probe before write). **Confidence:** HIGH for
`File.OpenRead` share mode (v1 code), MEDIUM for AV interaction.

---

### P-10: OneDrive Files On-Demand: what hydrates, and the skip-if-unchanged cost

**What goes wrong:**
- Anything that opens a placeholder for data (hash, pack, `File.OpenRead`) downloads it. Metadata from directory
  enumeration and `File.GetAttributes` does not. But opening a *handle* for metadata can too: a Cygwin
  report (ls/stat on OneDrive causing downloads) shows that opens made during stat-like checks triggered recall, and
  MS filter guidance warns attribute-only opens may be converted to data access. A status sweep that opens a
  handle per file (for example to stat the mtime precisely, to fix P-01 for status) would download the user's
  cloud saves.
- C2 requires *definitive equality* (full SHA-256) before any skip. On a OneDrive-redirected Documents folder with
  dehydrated files, pressing Backup on an unchanged game downloads every online-only file, then hashes it, finds
  equal, and writes nothing. Same bytes as a backup, no backup to show for it.
- Offline or provider not running: opens fail with cloud-file error codes that arrive as `IOException`. v1's
  `FileSystemFault.Is` (any `IOException`/`UnauthorizedAccessException`) files them under "unreadable", so the
  game is `-partial` and restore is blocked because of connectivity.
- `FILE_ATTRIBUTE_RECALL_ON_OPEN` appears only in directory-enumeration classes (MS docs), so it is invisible on a
  `File.GetAttributes` result; `FILE_ATTRIBUTE_RECALL_ON_DATA_ACCESS` is the one to test, and neither has a named
  `FileAttributes` member (cast the raw value).
- Walking into a cloud *folder* populates its placeholders (listing, no data download); that is slow, not costly.

**How to avoid:**
- Status sweep: enumeration metadata only, no handles, no `LinkTarget` calls on files that are not
  `ReparsePoint`-flagged. Tag in the wiki: "status never opens a file".
- Mark dehydrated files in the `Snapshot` (raw attribute bits). Equality pass on a snapshot with dehydrated files
  shows progress text "Reading from OneDrive" and honours cancel; consider that for dehydrated files length+mtime
  equality against the baseline manifest is what the cloud provider itself uses and decide in Phase 4 whether
  "equal metadata + dehydrated" counts as equal (cheap, slightly weaker) or must hydrate (spec-strict). Make
  that a recorded decision, not an accident.
- Classify cloud-provider errors separately from "locked" in the typed outcome (`Offline`/`ProviderUnavailable`),
  so the UI says "OneDrive is not available" and does not suggest closing the game.
- W3 fixture: placeholder generator only where the machine has OneDrive (skip with reason); a *fake-attribute*
  unit test covers the classification logic everywhere.

**Warning signs:** `File.OpenHandle`/`FileStream` in the status path; a bulk "status" run that triggers OneDrive
download notifications; users with OneDrive reporting every backup as slow.

**Phase to address:** Phase 4. **Confidence:** MEDIUM (MS docs for attribute semantics, Cygwin thread for the stat
caveat; no real-placeholder test run here).

---

### P-11: Time in archives: DOS timestamps, clamp, archive-name ordering across DST and time zones

**What goes wrong:**
- ZIP entry times have 2-second resolution, no time zone, and a valid range of 1980-01-01 to 2107-12-31 23:59:58.
  `ZipArchiveEntry.LastWriteTime` throws `ArgumentOutOfRangeException` outside it (MS docs). v1 clamps correctly
  (BackupService.cs:885-889). A rewritten `ArchiveWriter` that sets `entry.LastWriteTime` straight from the file
  throws for games that stamp saves with 1970, 1601 or year-2099+ times, and the backup fails.
- The entry time is local wall-clock. Interpreting it on another machine or across a DST change shifts it by an
  hour; the 2-second tolerance (C1) is only valid on the machine and time zone that wrote it. Legacy comparison
  (v1's mtime verdict) keeps that weakness; do not "improve" it silently.
- The manifest is UTC and authoritative, so `SetLastWriteTimeUtc` after extraction (C1) works, but the same clamp
  logic must not be applied to the manifest value; a pre-1980 mtime is stored and restored true.
- `ArchiveName` carries a local-time stamp `yyyy-MM-dd_HHmmss`. On a DST fall-back the same wall-clock second
  occurs twice (v1 knows, BackupService.cs:267-271); after a time zone change a new archive can parse *older* than
  an existing one. "Newest complete archive" is the baseline for skip-if-unchanged and for status, so a wrong
  "newest" means comparing against an old baseline and either skipping wrongly (no: C2 needs hash equality, so
  wrong skip is unlikely) or backing up redundantly and showing the wrong "changed since".
- Same-second collision suffix `-1`, `-2`: comparing file names as strings puts `...101010-1.zip` *before*
  `...101010.zip` (`-` is 0x2D, `.` is 0x2E), i.e. the later archive sorts earlier. v1 papers over it by falling back
  to last-write time for suffixed names (BackupService.cs:270).

**How to avoid:**
- `ArchiveName` is a record `(LocalStamp, Kind, Sequence)` with its own comparer; never sort by raw string. A
  fixture covers `-1`, `-partial`, `-partial-1`, `-pre-restore`, same-second pairs.
- "Newest" = manifest `createdUtc` when present; for legacy archives, the name stamp interpreted with
  `TimeZoneInfo.Local` and ambiguous times resolved to the *earlier* instant, then sequence. Never file mtime (a
  copy by F4 or a sync client changes it).
- The clamp lives in exactly one place (`DosTime.Clamp`) with a table-driven test over 1601, 1969, 1979-12-31,
  1980-01-01, 2107-12-31, 2108, and `DateTime.MinValue`.
- Manifest times: serialise as UTC ISO-8601 with full 7-digit precision; compare by `Ticks`; never mix `DateTime`
  and `DateTimeOffset`; assert `Kind == Utc` at the boundary.
- A DST test with a fake `TimeZoneInfo` (use `TimeZoneInfo.FindSystemTimeZoneById` for a zone with fall-back, or a
  custom adjustment-rule zone: works on Linux too).

**Warning signs:** `entry.LastWriteTime = file.LastWriteTime` without a range check; `OrderBy(name)` on archive
names; archive-listing code using `File.GetLastWriteTime`.

**Phase to address:** Phase 2 (`ArchiveName`), Phase 4 (writer, baseline selection, legacy compare).
**Confidence:** HIGH (MS docs, v1 code).

---

### P-12: `TimeProvider` misuse

**What goes wrong:** B4 says every clock read goes through `TimeProvider`, but the bans and the tests leave gaps.
- `DateTime.Now` is banned (A3) but not `DateTime.UtcNow`, `DateTime.Today`, `DateTimeOffset.Now/UtcNow`,
  `Stopwatch.StartNew/GetTimestamp`, `Environment.TickCount(64)`, `Task.Delay(TimeSpan)`, `Task.WaitAsync(TimeSpan)`,
  `new CancellationTokenSource(TimeSpan)`, `Thread.Sleep`, `System.Timers.Timer`, `DispatcherTimer` in view models.
  Each needs the `TimeProvider` overload (`Task.Delay(TimeSpan, TimeProvider)`, `WaitAsync(TimeSpan, TimeProvider)`,
  `new CancellationTokenSource(TimeSpan, TimeProvider)`, `PeriodicTimer(TimeSpan, TimeProvider)`).
- `GetLocalNow()` uses `TimeProvider.LocalTimeZone`, which the fake can set; direct `TimeZoneInfo.Local` does not.
  Archive names (P-11) must come from `GetLocalNow()` so tests control the zone.
- The filesystem has its own clock. A fake clock jumped to 2030 while files carry real 2026 mtimes makes
  "stale temp older than N minutes" decisions test the wrong thing. Stale-temp logic must take both the age and the
  "now" from the provider *and* tests must set file times explicitly through the seam.
- `FakeTimeProvider.Advance` runs timer callbacks synchronously on the caller's thread; continuations of awaited
  `Task.Delay` do not. Tests that `Advance()` and immediately assert still need an awaited condition. The fake lives
  in `Microsoft.Extensions.TimeProvider.Testing` (a test-only package, allowed) or a 30-line hand-written subclass;
  decide once.
- Debounce for search (E3) belongs behind the provider but the UI timer behind the UI-thread interface; one fake
  must drive both so a test does not need two `Advance` calls.
- Throughput (MB/s) smoothing and "elapsed" display use `GetTimestamp`/`GetElapsedTime`, not `GetUtcNow` subtraction
  (wall clock can jump).

**How to avoid:** Extend the A3 ban list with the symbols above (fixture build for each). Add a review check in the
Phase 2 plan that every time-dependent contract takes `TimeProvider` in its constructor, not via static default.

**Warning signs:** A test with `Task.Delay(50)` or `Thread.Sleep` to "let the clock move"; a `TimeProvider.System`
default parameter value.

**Phase to address:** Phase 2 (bans, fake), Phase 4 and 7 (consumers). **Confidence:** HIGH.

---

### P-13: BannedApiAnalyzers: where the ban list leaks

**What goes wrong:** A3 bans named mutating overloads outside `IFileOperations`; the list is incomplete from day one
and decays at every SDK bump.
- *New overloads.* Each .NET release adds overloads (`File.WriteAllText` async variants, `ZipFile.*Async`,
  `ZipFileExtensions.ExtractToFileAsync`, `ZipArchive.CreateAsync` exist in .NET 10; options-based `ExtractToDirectory`
  overloads arrive in .NET 11). A per-overload list written today misses them. `global.json` pins the SDK, but
  `rollForward: latestFeature` still moves.
- *Not named "mutating" but mutating:* `File.Create`, `File.Open`, `File.OpenWrite`, `File.AppendText`,
  `File.CreateText`, `File.OpenHandle` (write modes), `new FileStream(path, FileMode.Create/...)`,
  `new StreamWriter(string)`, `File.Copy`, `File.SetAttributes`, `File.SetLastWriteTime*`,
  `File.CreateSymbolicLink`, `Directory.CreateDirectory`, `Directory.CreateSymbolicLink`,
  the `FileInfo`/`DirectoryInfo`/`FileSystemInfo` instance methods (`MoveTo`, `CopyTo`, `Delete`, `Replace`,
  `Create`, `Refresh`-free setters such as `LastWriteTimeUtc`, `Attributes`, `IsReadOnly`),
  `ZipFile.ExtractToDirectory`, `ZipFileExtensions.ExtractToDirectory/ExtractToFile`, `ZipFile.Open` in `Update` mode.
  An overload cannot be banned "only for write mode", so `File.Open`/`FileStream` constructors are banned whole
  outside the seam and reads go through a seam read method.
- *Property accessors.* `P:System.IO.FileSystemInfo.LastWriteTimeUtc` bans the getter too; the analyzer's docs do not
  say whether accessor IDs (`M:...set_X`) work. Needs a fixture; if not, ban the property and add a Core wrapper
  for reads.
- *Attributes, P/Invoke, registry.* `[DllImport]`/`[LibraryImport]` give any assembly a mutation route
  (`MoveFileEx`, `DeleteFile`); the analyzer docs do not state attribute support. CLAUDE.md's "the app does not touch
  the registry" is enforced by discipline today: ban `T:Microsoft.Win32.Registry` and `T:Microsoft.Win32.RegistryKey`
  (shared framework on `net10.0-windows`) in both projects.
- *Syntax forms.* Method-group conversion (`list.ForEach(File.Delete)`), `using static`, and extension-call syntax
  must each have a failing fixture; do not assume.
- *Type bans are cheap where reads are not needed:* `T:System.IO.Compression.ZipFile`, `T:...ZipFileExtensions`
  (own code opens `ZipArchive` over seam streams), `T:System.IO.FileSystemWatcher`, `T:System.Diagnostics.Process`
  outside the shell-open class.
- *Suppression creep.* The seam file needs a `#pragma warning disable RS0030`. Once pragmas work in one file they
  appear in others. A curated `NoWarn` list under `AnalysisLevel=latest-all` is also the natural place for RS0030
  to disappear.
- *Scoping.* `BannedSymbols.txt` added via `Directory.Build.props` applies to test projects too, whose fixtures need
  real file mutation; per-project files only.
- *Analyzer-set side effects:* `latest-all` turns on CA1031 (general catch), which collides with "services never throw
  across their boundary"; and CA2007 (`ConfigureAwait`) which is wanted in Core and wrong in App. Decide the
  suppression list per project deliberately.
- *Architecture tests are vacuous in one direction:* the compiler elides unused assembly references, so "Core
  references no `System.Windows*`" can pass trivially, and P/Invoke is not an assembly reference at all.

**How to avoid:**
- A *completeness test* (Phase 2): reflect over `File`, `Directory`, `FileInfo`, `DirectoryInfo`, `FileSystemInfo`,
  `ZipFile`, `ZipFileExtensions`, `ZipArchive*`, `FileStream` public members whose names match a mutating-verb list
  (Move, Delete, Write, Append, Create, Open, Copy, Replace, Set, Extract, Update); assert the number of overloads
  per name equals the number of matching lines in `BannedSymbols.txt`, or the member is on a reviewed allow-list.
  An SDK bump that adds an overload fails this test, not production.
- A second test: assert `#pragma warning disable RS0030`, `SuppressMessage(..."RS0030")` and
  `dotnet_diagnostic.RS0030` appear in exactly one file (the seam) by text scan.
- A reflection test over each product assembly for methods with `MethodAttributes.PinvokeImpl` outside an allow-list,
  to cover the case the analyzer cannot.
- Failing-fixture build for each rule *category*: overload, constructor, extension syntax, method group, `using
  static`, attribute, property setter, type ban, and pragma-leak.

**Warning signs:** A ban list shorter than ~60 lines; no fixture for constructors; an ban that passes a fixture only
because the fixture used the exact form the author had in mind.

**Phase to address:** Phase 2 (A3). **Confidence:** MEDIUM. The analyzer help page documents `T:`, `M:`, `P:`, `F:`,
`E:`, `N:` forms and constructors, and is silent on accessors, extension methods, attributes and method groups, so
each of those is "prove with a fixture".

---

### P-14: Single-instance mutex

**What goes wrong:**
- **Garbage collection.** `var mutex = new Mutex(...)` as a local in `OnStartup` is collectable once last used; the
  finalizer closes the handle and a second copy starts. Hold it in a `static` field for the process lifetime.
- **`async void OnStartup`.** Any `await` before the mutex line can move the continuation to another thread. Mutex
  ownership is thread-affine: `ReleaseMutex` from a different thread throws. Create the mutex as the first
  synchronous statement and *never release it explicitly*; process exit releases it. Use `initiallyOwned: false` and
  trust `createdNew`; never `WaitOne` (that is where `AbandonedMutexException` comes from).
- **Elevation.** A mutex created by an elevated process gets a default DACL that excludes the non-elevated token of the
  same user, so the second launch's constructor throws `UnauthorizedAccessException`. Treat that exception as
  "already running" (MEDIUM; the mechanism is standard, confirm with a quick spike).
- **`Local\` vs `Global\`.** `Local\` is per logon session: the same user in a second session (fast user switching,
  RDP) can start a second copy that shares `%LOCALAPPDATA%` journals and the catalog, defeating F5. Use
  `Global\SavegameBunker.<user SID>` (non-admin users can create global *mutexes*; the privilege restriction is for
  file mappings and symlinks). A bare `Global\SavegameBunker` would let one user's copy block every other user; a
  bare `Local\` name is not per-user across sessions.
- **Wrong "who is running".** The second copy was launched with a catalog path argument; the message must say that
  it was ignored, or the user thinks the app crashed. FEATURES.md already proposes raising the first window; that
  needs `SetForegroundWindow` and fails across elevation levels.
- **Tests.** Acceptance, App and Core tests run in parallel in one process or machine; a fixed mutex name serialises
  or breaks them. The name is an injected parameter with a per-test value; production passes the constant.
- **Crash.** A crashed first instance releases the mutex when the kernel object's last handle closes; there is no stale
  state, but an *orphaned child* (a lingering `explorer /select` is not a handle holder) is irrelevant. Do not add a
  lock file; it can go stale, which the mutex cannot.

**How to avoid:** One `SingleInstanceGuard` class constructed first in `App.OnStartup`, name injected, `static`
reference, `UnauthorizedAccessException` handled, no `WaitOne`, no `ReleaseMutex`. Test: second guard with the same
name in the same process returns "not first"; a child-process test on Windows only for the elevation path is
optional.

**Warning signs:** `using var mutex`; `ReleaseMutex` in `OnExit`; hard-coded mutex name in a test project.

**Phase to address:** Phase 3 (F5). **Confidence:** HIGH for GC and thread affinity, MEDIUM for ACL and namespace
behaviour.

---

### P-15: Linux test runner: semantics that differ from the Windows catalogs it tests

**What goes wrong:** Core tests pass on Linux and the same logic is wrong on Windows (or the other way round).
- `Path.GetFullPath("C:\\Games\\x")` on Linux is a relative file name; `Path.IsPathRooted`, `GetDirectoryName`,
  `GetFileName`, `Path.Combine` with backslashes all behave differently. C1's note that "Linux `Path` behaviour is
  no oracle" must be a lint, not a sentence: Core code that handles *catalog* or *archive* paths uses its own
  `WindowsPath` helpers (split on both separators, drive and UNC recognition), never BCL `Path` on user strings.
  `Path` is for real local paths the OS will open.
- `Path.GetInvalidFileNameChars()`/`GetInvalidPathChars()` return only NUL (and `/`) on Linux. Using them to validate
  `GameId`, entry names or paths passes `a:b` on the Linux leg (P-02).
- ext4 is case-sensitive: fixtures that create both `Save.dat` and `save.dat` as real files work on Linux and fail
  on NTFS, and tests that restore such an archive "successfully" on Linux prove nothing. Build collision archives
  in memory with `ZipArchive`, and assert the *refusal*; never extract them in a test.
- Fixtures with names Windows cannot create (`CON`, `a.`) are the reverse: easy on Linux, impossible via normal APIs
  on Windows. Use in-memory archives for validator tests so both legs run the same test.
- `OrdinalIgnoreCase` uses .NET's own casing table, consistent across platforms since .NET 5, but NTFS uses its
  `$UpCase` snapshot; characters added to Unicode after the volume was formatted may differ. Document, do not chase.
- `string.Normalize` needs ICU. On Linux without `libicu` the runtime does not start unless `InvariantGlobalization`
  is on, and in invariant mode normalisation is documented as unsupported for non-ASCII on older runtimes (verify on
  .NET 10 with `"e\u0301".Normalize(NormalizationForm.FormC)`). GitHub's ubuntu-latest has ICU; a container
  runner (`runtime-deps` image) may not. The C1 NFC rule must not silently degrade to a no-op under invariant mode:
  add a startup self-check test that normalises a known pair and asserts the result.
- `File.SetLastWriteTimeUtc` precision differs (ext4 ns, NTFS 100 ns, exFAT 10 ms, FAT32 2 s); compare mtimes with an
  explicit tolerance parameter in tests, and keep the production comparer exact on ticks.
- Permission-denied fixtures: `chmod 000` does nothing when the container runs as root; the test then fails to see the
  denial. Detect root and skip with a reason.
- Line endings and BOM: Windows checkouts (`autocrlf`) change fixture bytes. F3's byte-for-byte catalog compare and
  checked-in `.zip` fixtures need `.gitattributes` (`*.zip binary`, catalog fixtures `-text`) (M-03).
- `HOME`-style environment: `%APPDATA%`, `%DOCUMENTS%` do not exist on Linux; the `PathResolver` seam takes a
  `KnownFolders` fake, and test catalogs must use temp-root-relative paths or fake folder values.

**How to avoid:** Phase 2 lints: ban `Path.GetInvalidFileNameChars`/`GetInvalidPathChars` and `Path.GetFullPath` on
catalog strings in Core (call sites go through `WindowsPath`). Each Windows-semantic Core test carries
`[Trait("Platform","any")]` and runs on both legs in CI; any test that needs real NTFS behaviour is
`[Trait("Platform","windows")]`.

**Warning signs:** A Linux-only green test of a rule whose Windows version is untested; `Path.` calls on strings that
came from `games.json`.

**Phase to address:** Phase 2 (lint, helpers), Phase 3 (PathResolver), Phase 4 (validator). **Confidence:** HIGH
for the BCL behaviour, MEDIUM-LOW for the invariant-mode normalisation detail (verify).

---

### P-16: xUnit parallelism and real-filesystem fixtures

**What goes wrong:**
- xUnit runs test classes (collections) in parallel. Anything process-global leaks between tests:
  `Environment.SetEnvironmentVariable("APPDATA"...)` for `PathResolver` tests,
  `Directory.SetCurrentDirectory`, culture, the journal directory under `%LOCALAPPDATA%`, the single-instance mutex
  name, a shared temp folder name.
- Cleanup fails on Windows: Defender/indexer hold handles; deny-ACL fixtures cannot be deleted until the ACE is
  removed; a crashed test leaves undeletable folders that accumulate on dev machines and CI.
- `Directory.Delete(root, true)` on a fixture root that contains a junction: .NET deletes the junction, not its target
  (checked), but a fixture that junctions *outside* the temp root and a careless cleanup is one path typo from
  deleting real data.
- `File.CreateSymbolicLink` needs Developer Mode or elevation on Windows; windows-latest runs elevated, a developer
  machine often does not. A fixture that throws `UnauthorizedAccessException` there fails instead of skipping.
- Crash-point tests (D3) count N = 1, 2, 3 ... until completion: each iteration needs a fresh root; reusing one
  makes iteration N see iteration N-1's leftovers.
- Real-FS timing: `Task.Delay(20)` to get distinct mtimes (v1 does, CONCERNS.md) is flaky on coarse-resolution
  volumes. Set mtimes explicitly.

**How to avoid:**
- One `TempRoot` fixture per *test*: `Path.Combine(Path.GetTempPath(), "sbk-" + Guid)`, disposed with: reset ACLs,
  clear read-only bits, delete with 3 retries, never delete a path that does not start with the root.
  Phase 1 adds an `sbk-*` sweeper at test-run start (older than 1 day).
- Every piece of process-global state is an injected parameter in production code (env resolver, journal dir, mutex
  name); tests never set env vars. Add `[assembly: CollectionBehavior(DisableTestParallelization = true)]` only for
  the one project that cannot avoid it, not solution-wide.
- A capability probe (`CanCreateSymlink`, `IsRoot`, `IsElevated`, `HasOneDrive`) turns missing capability into a skip
  with the `ENV:` prefix from P-08, never a failure and never a silent pass.
- Junction targets are created inside the temp root only; assert in the fixture helper.

**Warning signs:** `Environment.SetEnvironmentVariable` in any test; leftover `sbk-*` folders; a test project with
`DisableTestParallelization` as the "fix" for a flake.

**Phase to address:** Phase 1 (fixture generators), Phase 2 (shared test utilities). **Confidence:** HIGH.

---

### P-17: `Progress<T>` without a `SynchronizationContext`, and late progress in production

**What goes wrong:** Known in this repo (CLAUDE.md): in the test host `Progress<T>` posts to the thread pool, so
reports arrive late and out of order. In v2 the same class causes two further problems.
- Progress callbacks can fire *after* the awaited operation returned. A view model that sets "100%" or
  `CurrentFile` from a late callback shows a finished operation as running, or writes into a row that the queue
  already moved on from (E1: "only the queue writes row state").
- Per-file reports on a 50,000-file save flood the dispatcher; the UI stutters while hashing for skip-if-unchanged,
  exactly the progress that must prove the app is not hung.

**How to avoid:**
- Contract (Phase 2): Core takes `IProgress<T>`; Core tests and acceptance drivers pass a synchronous
  `RecordingProgress<T>` that appends on the calling thread. No `Progress<T>` in any test.
- Every report carries the operation id; the queue drops reports whose id is not the current item. A late report is
  then a no-op by construction, and a test calls it after completion to prove so.
- Throttle on the producer using `TimeProvider.GetTimestamp` (about 10 Hz, plus a final report), not in the UI.
- In App tests the UI-thread abstraction (E3) is a synchronous implementation; production uses `Dispatcher`.

**Warning signs:** `WaitForAsync` appearing in new Core tests; a progress value that changes after "Done".

**Phase to address:** Phase 2 (contract), Phase 7 (queue). **Confidence:** HIGH.

---

### P-18: Cancellation versus "services never throw"

**What goes wrong:** The error contract says services never throw across their boundary, implemented as a broad
`catch (Exception)` (v1 does, BackupService.cs:241). With `CancellationToken` everywhere (D4) the catch swallows
`OperationCanceledException` and reports "Backup failed: The operation was canceled." Or the opposite: cancellation
propagates as an exception out of a service, hits `AsyncRelayCommand`, and surfaces as a crash dialog (an exception
escaping a command's task surfaces on the UI thread, per CLAUDE.md). Further: a cancelled backup must delete its
`.tmp`, and the cleanup must not use the cancelled token; cancel during hashing in the status sweep must not leave
rows stuck "busy".

**How to avoid:** Typed outcome includes `Cancelled` as a first-class kind. One helper turns exceptions into outcomes:
`catch (OperationCanceledException) when (ct.IsCancellationRequested) -> Cancelled`; every other exception ->
`Failed(code)`. Cleanup in `finally` uses `CancellationToken.None`. Restore checks the token only at the stage
boundaries listed in D1 and a test cancels at each boundary (use the same call-index harness: cancel after call N).
`CA1031` stays suppressed *only* inside that one helper.

**Warning signs:** `catch (Exception)` returning `Fail` with no cancellation branch; tests that only cancel before the
operation starts.

**Phase to address:** Phase 2 (contract), Phase 4 and 5 (tests). **Confidence:** HIGH.

---

### P-19: ZIP format details that bite in the new writer and reader

**What goes wrong / how to avoid, one by one:**
- **Entry-name encoding.** MS docs disagree in this session: the constructor page says that with `null` encoding an
  entry without the UTF-8 flag is decoded with the *system default code page* (and ASCII-only names are written
  without the flag), the best-practices page says entries are decoded as UTF-8. Pass an explicit UTF-8 encoding
  without BOM for both read and write so Windows and the Linux leg agree, and test with a non-ASCII name written by
  a stub that omits the flag. Passing any non-UTF-8 encoding for write throws. LOW-MEDIUM until tested.
- **Directory entries.** Empty directories are entries ending in `/` with length 0. `ExtractToFile` on one would
  create a file. Detect by trailing `/` (never by `Path.GetFileName` on a Windows-only assumption), create the
  directory, and cross-check against the manifest's `emptyDirectories`. Archives made by other tools may omit
  directory entries for non-empty directories; do not require them.
- **ZIP64.** `ZipArchive` writes ZIP64 automatically past 4 GB or 65,535 entries. A 4 GB test fixture is too slow for
  every CI run, but **65,536 tiny entries** triggers the ZIP64 end-of-central-directory record in seconds; test that
  (read, verify, restore, and a manual extract with a second tool if available). Add one nightly sparse-file case
  for the 4 GB threshold. Never open a ZIP in `Update` mode (loads entries into memory; the docs warn against it).
- **Entry order.** The manifest needs hashes known only after packing, so it is the *last* entry; Explorer shows it
  last. Reading it is by central-directory lookup, so order does not matter to the verifier.
- **CRC.** .NET 10 does not validate entry CRC-32 on read (validation arrives in .NET 11). The SHA-256 verification
  must read each entry to the end and compare; the manifest hash is the only integrity check until then, so a
  verifier that stops at "entry opens fine" proves nothing. `InvalidDataException` from a corrupt deflate stream is a
  normal verifier outcome (`Corrupt`), not a crash.
- **Size trust.** The runtime enforces that `entry.Open()` never yields more than `entry.Length` (MS docs), so
  checking the declared length against the manifest and the v1 cap *before* reading is sufficient; the manifest
  entry itself needs a cap (say 64 MB or entry-count-based) so a hostile manifest cannot exhaust memory.
- **Long paths.** .NET opens paths over 260 characters on current Windows, so the app will happily write archives and
  trees that Explorer's manual restore cannot handle (SPEC §5 states this). Staging and aside names add roughly 40
  characters to the *parent* path; since they are renamed away, the live tree is unaffected, but during extraction
  a path that is fine in the final location can fail in staging. Test with a 255-character relative path.
- **Compression level.** Saves are often already compressed or tiny; `Optimal` costs CPU for little gain. Measure
  once on a real save set before fixing the level in the manifest/spec.

**Phase to address:** Phase 4 (writer, reader, verifier), Phase 5 (extract). **Confidence:** HIGH for CRC/Update/size
enforcement (MS docs), LOW-MEDIUM for encoding (docs conflict).

---

### P-20: Catalog writes: `File.Replace`, links and sync clients

**What goes wrong (F3):** Compare-then-replace is fine on a plain local NTFS file. Real catalogs are not always that.
- `File.Replace` (ReplaceFile) fails on some network shares and on FAT/exFAT volumes (the USB-stick catalog is the
  advertised portable use). Falling back to `Move` over the existing file reintroduces a non-atomic window.
- A sync client (OneDrive, Dropbox) holding the catalog open without share-delete makes the replace fail
  with a sharing violation; the bounded retry from D5 covers moves and deletes, so it must cover replace too.
- A catalog that is a symlink (dotfile-style setups): replacing the path replaces the link with a regular file,
  silently breaking the user's setup. A relative `backupRoot` is documented as resolving "next to the catalog file":
  next to the link or the target?
- The byte-for-byte compare sees a BOM or line-ending change if an editor re-saved the file; that is a "changed
  externally" refusal, which is correct but must read as such in the message.
- Hand-written comments are lost on every rewrite (CONCERNS.md); F2's `settings.json` partial-rewrite promise ("keeps
  unknown entries") needs `JsonObject` round-tripping, which also drops comments; decide whether `settings.json`
  comments are supported before writing the writer.

**How to avoid:** Resolve the catalog path once (P-05 resolver) and write at the target; temp file in the *same
directory*; replace with retry; on `File.Replace` failure for a documented reason (unsupported volume) report and keep
the old file, do not fall back to non-atomic overwrite. Fixtures: catalog on a symlink, read-only catalog, catalog held
open by another handle.

**Warning signs:** A catalog write test that only runs on `%TEMP%`.

**Phase to address:** Phase 3. **Confidence:** MEDIUM.

---

### P-21: WPF DataGrid and ContextMenu binding traps that the rebuild will hit again

**What goes wrong:** v1 recorded the read-only DataGrid and ContextMenu lessons; the new design (E3/E5) re-opens
them.
- **E3 versus DataGrid sorting.** Filtering "in the view model, not in `CollectionViewSource`" means the list the grid
  binds to is replaced or mutated by the view model. Column-header sorting applies `SortDescriptions` to the *view of
  the current collection*; replacing the collection drops the descriptions while the column keeps its sort arrow, so
  the glyph and the data disagree. Either keep one stable collection and mutate it in place (also preserves
  selection, scroll position and keyboard focus, which `Clear()` + `Add` loses on every rescan), or take over
  sorting in the view model: handle `DataGrid.Sorting` with `e.Handled = true`, sort in the VM, set
  `SortDirection` yourself.
- **Virtualisation and row-scoped state.** With recycling, container state (focus, an animation, a `ProgressRing`
  visibility set in code-behind) jumps rows. All row state lives on the row view model, set only by the queue.
- **Commit model.** A read-only grid never commits CellTemplate bindings (v1 lesson 6). The selection checkbox and
  header tri-state select-all repeat that. Decide in the design phase whether a plain `ListView`/`ItemsControl` with
  a `Grid` row template (no edit mode, no commit model) is enough; for a few hundred rows it avoids this whole class,
  at the cost of building column resize and sort.
- **ContextMenu is a separate visual tree.** `RelativeSource AncestorType=Window` fails silently (v1 lesson 2). Menu
  items need the row view model as `CommandParameter` and the command source via
  `PlacementTarget`: set `Tag="{Binding DataContext, RelativeSource={RelativeSource AncestorType=DataGrid}}"` in
  `RowStyle` and bind `{Binding PlacementTarget.Tag.BackupCommand, RelativeSource={RelativeSource AncestorType=ContextMenu}}`.
- **Right-click does not select.** The menu targets the clicked row; Ctrl+B and Ctrl+R target `SelectedItem`.
  Passing `SelectedItem` as the parameter for the menu makes "Back up" act on a different row than the one the
  user right-clicked. Menu uses `{Binding}` (the row), shortcuts use the selection; the UI acceptance script says so.
- **Keyboard shortcuts with a focused TextBox.** The search box has focus; Ctrl+B still fires on the selected row.
  Keep v1 behaviour but test it, since the queue now derives enablement and the selection may be stale after a
  filter.
- **Enablement is evaluated lazily.** With `RelayCommand` (which does not use `CommandManager.RequerySuggested`), a
  menu item's `CanExecute` updates only when `CanExecuteChanged` is raised. A queue that changes state without
  raising it leaves "Back up" enabled during a bulk run. Derive enablement from one `QueueState` change that raises
  `NotifyCanExecuteChanged` for every command, and App-test it (E4 asks for the bulk case).
- **Theme and scaling.** WPF-UI `ContextMenu` and `DataGridRow` styles are theme-dependent; check text scaling at
  125-150 % *in the menu popup too*, which does not inherit the window's layout transform.

**How to avoid:** Phase 6 picks the control with this list in hand; the UI-SPEC lists the binding pattern for menus;
Phase 7 adds App tests for stale sort glyph, in-place update (selection survives a rescan), menu-versus-selection
target, and command enablement under the queue.

**Warning signs:** `ItemsSource = new ObservableCollection` on every status sweep; `AncestorType=Window` inside any
`ContextMenu`; a sort arrow with unsorted data after a filter.

**Phase to address:** Phase 6 (control choice), Phase 7 and 8 (tests). **Confidence:** MEDIUM-HIGH (v1 experience
plus well-known WPF behaviour; the sort-glyph desync should be reproduced in a quick spike).

---

### P-22: Acceptance-suite drivers drift into testing implementation details

**What goes wrong:** The suite exists to answer "is v2 or the test wrong?". It stops doing that when:
- `V1Driver` heuristics become the specification: the mapping table of v1 result shapes to outcome kinds is itself
  untested code. When a V2 test fails and V1 passes, nobody knows whether the mapping or the engine is wrong. Keep
  the mapping tiny, unit-test it with captured v1 outputs, and review it as the one place where v1 knowledge is
  encoded.
- Assertions on incidental properties: entry order inside the zip, compression level, archive byte size, entry
  timestamps (2-second, local), the directory-tree comparison including directory mtimes, exact `-partial`
  suffix placement, `-N` collision numbering. Assert sets, and only through `IEngineDriver` result fields.
- `V2Driver` reaches around the boundary (`InternalsVisibleTo`, constructing a `Snapshot` or `RestorePlan` directly,
  reading the journal) to set up or check state. Fixtures are made only from files on disk (W3); checks only from the
  folder tree and the driver's outcome.
- Time policy differs: v1 has no clock seam, so "back up twice, expect two archives" needs a real >=1 s wait on
  `V1Driver` and a fake clock on `V2Driver`. Without an `AdvanceTime` method on the driver, tests sleep for both and
  the suite becomes slow; with a leaky one, tests encode v2's clock model. Give the driver a single
  `NextBackupMoment()` that each side implements its own way.
- The interface grows one method per v2 feature (`EnsureBackup` result classes, journal inspection). V1 cannot
  implement them, tests become v2-only, and V1 stops being the tie-breaker. Hold the line: the interface speaks in
  user-visible outcomes (backup, status, restore, load, resolve) plus warning kinds, nothing else.
- Decision-tagged tests multiply: every `[Trait("Decision", ...)]` test is a v1 skip. Track the count; a rising count
  means v2 is diverging faster than the wiki records.
- The "pending" machinery ages (P-08).

**How to avoid:** A Phase 1 driver review checklist (no internals, outcomes only, set-based assertions, one time
method); a CI check that `V2Driver` has no reference to non-public members (reflection test or
`InternalsVisibleTo` ban in Core); captured-output unit tests for the V1 mapping; skip counts per reason reported in
the CI summary.

**Warning signs:** A test helper named after a v2 class; tests with `Thread.Sleep(1100)`; assertions on
`entries[0]`.

**Phase to address:** Phase 1 (V1Driver and interface), Phase 2 (V2Driver skeleton), reviewed at each slice exit.
**Confidence:** MEDIUM (design judgement).

---

## Minor Pitfalls

### M-01: Files with trailing dot or space in the live save folder
Win32 normalisation maps `a.` to `a`; opening the enumerated name can open a different file or fail. Rare (made by
WSL/third-party tools). Prevention: report such names as unrepresentable in `skippedPaths` via the P-02 validator
rather than opening them. Phase 4.

### M-02: `.resx` lookup returns null silently
`ResourceManager.GetString` returns `null` for a missing key; a typed error code with no string shows a blank
dialog. Prevention: an App test that enumerates every error-code enum value and warning kind and asserts a
non-empty resource; fallback text is the code name. Phase 2 (pattern), Phase 7 (coverage test).

### M-03: Binary fixtures and `autocrlf`
Checked-in `.zip` and catalog fixtures are mangled by line-ending conversion on Windows checkouts (catalog files
matter because F3 compares bytes). Prevention: `.gitattributes` with `*.zip binary` and `-text` for fixture
directories, set before the first fixture is committed. Phase 1.

### M-04: SHA-256 API choice
Use `SHA256.HashData`/`IncrementalHash`/`SHA256.HashDataAsync`, not `SHA256Managed` (throws under FIPS policy). On
Linux the implementation needs OpenSSL; fine on runner images, not on minimal containers. Phase 2.

### M-05: Read buffer size
`FileStream` defaults to a 4 KB buffer; v1 uses a fixed copy buffer (`CopyBufferSize`). For hashing large saves use
81920 or more and `FileOptions.SequentialScan`. Phase 4.

### M-06: A `.savegamebunker` folder in a *live* save folder
C1 handles the hand-copied case. Also exclude it from the status walk, from the equality pass and from the overlap
logic, or a hand-copied folder makes every status "changed". Phase 4.

### M-07: Quick-removal and drive letters for the safety archive
Recovery stores absolute paths (D2). A USB backup volume can return under another letter; "safety archive not
readable" must be reported as *volume not found*, not *corrupt*, and must not disable the "put old saves back" action,
which does not need the archive. Phase 5.
**Corrected 2026-12-10 (spike 01, `f9d07f6`):** this holds only while the old folder is known to be complete. A failed
delete of the aside folder leaves it half-deleted under the same name, so "put old saves back" must not draw on `old`
once cleanup may have started (see `docs/wiki/pitfalls/folder-swap-on-windows.md`).

### M-08: Game launcher recreates the save folder at start
Not only mid-swap: after a crash, a game launched before the user answers the recovery prompt recreates the live
folder (state `live + old`, or `live + old + new`). The prompt must re-read disk state on button click and refuse if
the state changed since display. Phase 5 / 7.

### M-09: Architecture tests by reference scanning
See P-13: unused references are elided, P/Invoke is invisible. Pair the reference test with a banned-symbol check and a
`PinvokeImpl` reflection test. Phase 2.

## Technical Debt Patterns

| Shortcut | Immediate Benefit | Long-term Cost | When Acceptable |
|----------|-------------------|----------------|-----------------|
| Wrap `ZipFile.ExtractToDirectory` as the "one call" | Fewest lines for restore | Silent name rewriting, no containment guarantee, no per-entry hash/mtime/cancel hook (P-02) | Never in v2 |
| Build the manifest from the walk `Snapshot` | Reuses one type, no second stat | Good archives fail verification (P-01) | Never |
| Sort archives by file name | One-line listing | Wrong "newest" across `-N`, DST, time zones (P-11) | Never |
| `Progress<T>` in Core tests with `WaitForAsync` | Matches v1 test style | Flaky on load; masks late-report bugs (P-17) | Only in App tests that target the dispatcher itself |
| Static mutex name / env-var setters in tests | Simple tests | Cross-test interference (P-14, P-16) | Never |
| Per-overload ban list with no completeness test | Fast to write | Silent hole at every SDK bump (P-13) | Only if the completeness test exists |
| Treat `Directory.Exists == false` as "nothing to protect" | Short code | Dangling link, offline drive, ACL denial all read as empty (P-05) | Never |
| Skip dynamic-skip tooling and let V2Driver throw | No new package | Red CI for pending slices, then the rule gets waived | Never |
| Compare overlap with `StartsWith` | Looks right in tests | Sibling-prefix and root-separator bugs (P-06) | Never |

## Integration Gotchas

| Integration | Common Mistake | Correct Approach |
|-------------|----------------|------------------|
| NTFS directory enumeration | Trust enumerated size/mtime for open files | Stat the open handle or record bytes actually read (P-01) |
| OneDrive Files On-Demand | Open a handle in the status sweep; hash dehydrated files without telling the user | Metadata-only status; progress copy and cancel for hydration; separate offline error kind (P-10) |
| Win32 `GetFinalPathNameByHandle` | Default flags on SMB; `StartsWith` compare; `Directory.Exists` for ancestors | `FILE_NAME_OPENED` fallback, NT form for comparison, error-code ancestor walk, tri-state, time limit (P-06) |
| Windows name rules | BCL `Path` and `GetInvalidFileNameChars` in Core | Portable `ArchiveEntryPath` validator (P-02, P-15) |
| `System.IO.Compression` | `ZipFile` convenience APIs; `Update` mode; null encoding | `ZipArchive` over seam streams, explicit UTF-8, `Create`/`Read` only (P-19) |
| Named mutex | Local variable, `WaitOne`, `ReleaseMutex` after await | Static field, `createdNew`, never release, catch `UnauthorizedAccessException` (P-14) |
| xUnit v2 | `[Fact(Skip=...)]` for pending slices | `xunit.v3` or SkippableFact, reason prefixes, CI gate (P-08) |
| Sync clients (OneDrive/Dropbox) | Treat a restore swap as private | Document churn; retry replace on sharing violation (P-04, P-20) |
| Antivirus / indexer | Retry only moves | Retry opens-for-read and replace as well, bounded (P-09) |

## Performance Traps

| Trap | Symptoms | Prevention | When It Breaks |
|------|----------|------------|----------------|
| Hash pass then pack pass (skip-if-unchanged) reads every file twice | Backup of a changed game takes 2x | Early-exit the equality pass at the first differing file; reuse the hash from pass 1 only if the file is provably unchanged | Saves above ~1 GB or on USB/OneDrive |
| Equality pass on dehydrated cloud files | Hidden multi-GB download on "Backup" with nothing to back up | Decide metadata-equality for dehydrated files (P-10); progress text | OneDrive-redirected Documents |
| Per-file progress reports | UI stutter while hashing | Producer-side throttle ~10 Hz with `TimeProvider.GetTimestamp` (P-17) | 10k+ files |
| Per-file `Flush(true)` | Backup 10x slower on HDD | Flush only archive, journal, catalog (P-07) | Any |
| Dead SMB path resolved on UI thread at load | Startup frozen 20-60 s | Off-thread, per-path timeout, per-volume `Unknown` cache (P-06) | Any offline NAS |
| Manifest as one JSON string in memory | Large allocation for 100k files | Stream with `Utf8JsonWriter`; cap on read | 100k+ files (rare for saves) |
| `Optimal` deflate on incompressible saves | CPU-bound backup | Measure; consider `Fastest` | Large compressed-asset saves |
| One archive per attempt for refused restore | Archive folder fills | Probe readability before writing (P-09) | Repeated retries on a locked save |

## Security Mistakes

| Mistake | Risk | Prevention |
|---------|------|------------|
| Trusting `ExtractToDirectory` containment | Write outside staging through a link in the destination chain | Own extractor, fresh staging dir, `CreateNew` (P-02) |
| Reserved device or stream names accepted | Data sent to a device; ADS written | Reject in the validator (P-02) |
| Zip bomb through manifest entry or entry count | Memory exhaustion on restore of a hostile archive | Cap manifest size and entry count before reading; v1 size cap on payload (P-19) |
| Journal paths trusted blindly at recovery | A hand-edited or stale journal makes recovery move arbitrary folders | Recovery validates that staging and aside names contain the plan's operation id and sit next to the recorded save folder; refuses otherwise (extends D2) |
| Overlap check with a TOCTOU gap | Backup root inside a save folder after a junction change | Re-resolve immediately before the mutation, as F1 states, and treat `Unknown` as refusal at action time (P-06) |
| Mutex name without user SID, global | Another user's copy blocks the app | SID-qualified `Global\` name (P-14) |

## UX Pitfalls

| Pitfall | User Impact | Better Approach |
|---------|-------------|-----------------|
| "Backup failed: the operation was canceled" | User thinks cancel broke something | `Cancelled` outcome with calm copy (P-18) |
| Restore refused with "Partial" jargon | Player does not know which file | Name the file and say "close the game first"; say when OneDrive/AV is the cause (P-09, P-10) |
| Interrupted-restore prompt for harmless cleanup | Prompt fatigue | Distinguish "needs a decision" from "finished, cleanup pending" states in the table (P-04) |
| Second launch exits silently or ignores its catalog argument | Looks like a crash | Message names the running copy and says the argument was ignored (P-14) |
| Sort arrow with wrong order | Distrust of the list | Own the sort in the VM or keep one collection (P-21) |
| Offline OneDrive shown as "locked" | Wrong remedy | Separate outcome kind and copy (P-10) |

## "Looks Done But Isn't" Checklist

- [ ] **Backup writer:** Often missing `Flush(true)` *after* the archive is disposed and *before* the rename. Verify
  in the recorded call log.
- [ ] **Manifest:** Often built from the walk. Verify a stale-walk fixture still passes the verifier (P-01).
- [ ] **Entry-name validation:** Often only on restore. Verify the writer rejects or skips what the restorer would
  refuse (P-03).
- [ ] **Restore swap:** Often tested with mocks only. Verify the recorded HResult fixtures for a held handle and the
  read-only aside delete on windows-latest (P-04).
- [ ] **Link swap:** Verify no mutation call ever receives the link path (P-05).
- [ ] **Overlap rule:** Often only ordinal compare on typed strings. Verify junction, `subst`, SMB loopback, nonexistent
  path, trailing separator, `D:\Backup` vs `D:\Backups`, and an offline share not blocking startup (P-06).
- [ ] **Ban list:** Verify the completeness test fails when an overload is deleted from `BannedSymbols.txt`, and that
  each syntax category has a failing fixture (P-13).
- [ ] **Single instance:** Verify the guard survives a forced GC (call `GC.Collect()` twice, start a second guard).
- [ ] **Pending gate:** Verify CI fails when a pending skip is present at a phase exit (P-08).
- [ ] **Skip-if-unchanged:** Verify cancel works during the hashing pass on a single row.
- [ ] **TimeProvider:** Verify no `DateTime.UtcNow`, `Stopwatch`, `Task.Delay(TimeSpan)` remain in Core and App view
  models (P-12).
- [ ] **Linux leg:** Verify the NFC pair test fails if normalisation becomes a no-op (P-15).
- [ ] **ZIP64:** Verify a 65,536-entry archive round-trips (P-19).
- [ ] **Late progress:** Verify a report after completion changes nothing (P-17).

## Recovery Strategies

| Pitfall | Recovery Cost | Recovery Steps |
|---------|---------------|----------------|
| Archive that fails its own manifest (P-01, P-03) | MEDIUM | The payload is intact; a "restore anyway, skipping manifest check" path is deliberately absent. Users extract manually from Explorer (the format keeps that open); ship a fixed verifier and offer "rebuild manifest from payload" only if the owner approves it, since it would weaken the check |
| Stray staging/aside folders after P-04 cleanup failure | LOW | Startup scan (D2 fallback) reports them; the aside folder holds the old saves, user may delete after checking |
| Junction replaced by a real folder (P-05) | HIGH | The old content is in the aside folder and the safety archive; restore it, recreate the link; this is why a unit test must forbid the call |
| Wrong "newest archive" baseline (P-11) | LOW | A forced "Back up anyway" creates a correct baseline; status self-corrects |
| Mutex collision between sessions (P-14) | LOW | Second copy's catalog write fails the F3 compare; no data loss, message tells the user |
| Pending skips merged by mistake (P-08) | MEDIUM | Re-run the gate over history; the phase exit is re-opened |
| Ban-list hole discovered late (P-13) | MEDIUM | Add the symbol, run the completeness test, audit call sites with a one-off grep |

## Pitfall-to-Phase Mapping

| Pitfall | Prevention Phase | Verification |
|---------|------------------|--------------|
| P-01 Manifest from bytes | 3 (contract in 1) | Stale-walk fixture verifies |
| P-02 Entry-name safety | 1 (validator), 3, 4 | Names corpus on both OS legs |
| P-03 Writer/restorer symmetry | 3 | Backup-then-plan round trip over corpus |
| P-04 Swap mechanics | 4 (classifier contract in 1) | Recorded HResult and read-only-aside fixtures |
| P-05 Link-target swap | 2 (resolver), 4 | Fault-injection log never sees link path |
| P-06 Overlap resolution | 2 | Spike notes in wiki; Windows adapter tests; offline share startup test |
| P-07 Durability | 3, 4, 2 | Call-log order assertion; torn-journal case |
| P-08 Pending gate | 0, 1, every exit | CI gate fails on pending |
| P-09 Locked files | 3, 4 | Share-mode test; no archive written on refused restore |
| P-10 OneDrive | 3 | Fake-attribute classification test; fixture where available |
| P-11 Time and naming | 1, 3 | Clamp table, DST zone, `-N` ordering fixtures |
| P-12 TimeProvider | 1 | Ban fixtures; fake-clock queue tests |
| P-13 Ban gaps | 1 | Completeness, pragma-leak, PinvokeImpl tests |
| P-14 Mutex | 2 | GC test; injected name; elevated spike |
| P-15 Linux semantics | 1, 2, 3 | Platform trait on every test; self-check for NFC |
| P-16 Fixtures and parallelism | 0, 1 | No env-var writes; leftover sweeper |
| P-17 Late progress | 1, 6 | Late-report test |
| P-18 Cancellation | 1, 3, 4 | Cancel at each boundary |
| P-19 ZIP details | 3, 4 | 65,536-entry and encoding fixtures |
| P-20 Catalog write | 2 | Symlink, read-only, held-open fixtures |
| P-21 WPF traps | 5, 6, 7 | App tests listed in P-21 |
| P-22 Driver drift | 0, 1, each exit | Driver review checklist |

## Sources

- Microsoft Learn, "Best practices for ZIP and TAR archives" (name sanitisation on Windows, best-effort containment,
  `entry.Length` enforcement, Update-mode memory, CRC validation arrives in .NET 11):
  https://learn.microsoft.com/en-us/dotnet/standard/io/zip-tar-best-practices (HIGH)
- Microsoft Learn, `ZipArchive` constructors (encoding rules): https://learn.microsoft.com/en-us/dotnet/api/system.io.compression.ziparchive.-ctor (HIGH; conflicts with the page above on read decoding)
- Microsoft Learn, `ZipArchiveEntry.LastWriteTime` (range 1980-2107, 2-second resolution, exceptions):
  https://learn.microsoft.com/en-us/dotnet/api/system.io.compression.ziparchiveentry.lastwritetime (HIGH)
- Microsoft Learn, `GetFinalPathNameByHandleW` (return-value semantics, volume-name flags, SMB access-denied note,
  no-drive-letter failure): https://learn.microsoft.com/en-us/windows/win32/api/fileapi/nf-fileapi-getfinalpathnamebyhandlew (HIGH)
- dotnet/runtime `FileSystem.Windows.cs` and `Directory.cs` (`MoveDirectory` root check, error mapping,
  `RemoveDirectoryRecursive` read-only and reparse handling), read from main during this session (HIGH for the quoted
  behaviour, MEDIUM for "main equals shipped .NET 10")
- Raymond Chen, "Why is the file size reported incorrectly for files that are still being written to?":
  https://devblogs.microsoft.com/oldnewthing/20111226-00/?p=8813 ; Microsoft Learn "File Times":
  https://learn.microsoft.com/en-us/windows/win32/sysinfo/file-times (HIGH)
- Microsoft Learn, placeholder guidance and file attribute constants (RECALL_ON_DATA_ACCESS, RECALL_ON_OPEN):
  https://learn.microsoft.com/en-us/windows-hardware/drivers/ifs/placeholders_guidance ; Cygwin thread on stat-triggered
  OneDrive downloads: https://sourceware.org/pipermail/cygwin/2024-March/255623.html (MEDIUM)
- Microsoft Learn, "Access denied on a Mutex" and `Mutex.OpenExisting` remarks (default DACL by creator context):
  https://blogs.msdn.microsoft.com/winsdk/2009/11/10/access-denied-on-a-mutex/ (MEDIUM; elevation case inferred)
- BannedApiAnalyzers help (syntax of BannedSymbols.txt, covered symbol kinds, silent on accessors/attributes/method
  groups): https://github.com/dotnet/roslyn-analyzers/blob/main/src/Microsoft.CodeAnalysis.BannedApiAnalyzers/BannedApiAnalyzers.Help.md (HIGH for what it says)
- xUnit v3 what's new and Xunit.SkippableFact migration guide (runtime skipping in v2 vs v3):
  https://xunit.net/docs/getting-started/v3/whats-new ; https://aarnott.github.io/Xunit.SkippableFact/docs/xunit-v3.html (HIGH)
- v1 code at the working tree (`v1.0.2`): `BackupService.cs` 241-300, 840-920; `RestoreService.cs` 120-230;
  `ReparseFile.cs`; `FileSystemFault.cs`; `.planning/codebase/CONCERNS.md`; `.planning/RETROSPECTIVE.md` lessons 2, 6 (HIGH)
- `.planning/MILESTONE-CONTEXT.md` decisions C1-C5, D1-D5, F1-F5, A3, B4, E3, §2.2 (locked context)

---
*Pitfalls research for: Windows game-save backup/restore rebuild (SavegameBunker v2.0)*
*Researched: 2026-12-07*
