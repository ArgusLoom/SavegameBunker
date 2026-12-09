---
type: concept
description: "Which filesystem layout each acceptance-suite generator builds, which v1 risk it reproduces, and which layouts cannot be built"
last_verified: 2026-12-09
status: stable
applies_to: both
sources:
  - tests/SavegameBunker.Tests/TestFileSystem.cs@v1.0.2
  - tests/SavegameBunker.Tests/BackupServiceTests.cs#L209-L232@v1.0.2
  - tests/SavegameBunker.Tests/BackupServiceTests.cs#L429-L451@v1.0.2
  - tests/SavegameBunker.Tests/BackupServiceTests.cs#L491-L522@v1.0.2
  - tests/SavegameBunker.Tests/BackupServiceTests.cs#L525-L554@v1.0.2
  - tests/SavegameBunker.Tests/BackupServiceTests.cs#L777-L794@v1.0.2
  - tests/SavegameBunker.Tests/BackupServiceTests.cs#L832-L857@v1.0.2
  - tests/SavegameBunker.Tests/BackupServiceTests.cs#L864-L881@v1.0.2
  - tests/SavegameBunker.Tests/SaveStatusScannerTests.cs#L99-L115@v1.0.2
  - tests/SavegameBunker.Tests/SaveStatusScannerTests.cs#L118-L132@v1.0.2
  - tests/SavegameBunker.Tests/RestoreServiceTests.cs#L104-L125@v1.0.2
  - tests/SavegameBunker.Tests/RestoreServiceTests.cs#L150-L174@v1.0.2
  - tests/SavegameBunker.Tests/PathCompareTests.cs#L28-L37@v1.0.2
  - src/SavegameBunker/Services/PathCompare.cs#L36-L49@v1.0.2
  - src/SavegameBunker/Services/ReparseFile.cs#L1-L31@v1.0.2
  - src/SavegameBunker/Services/DirectoryWalk.cs#L186-L190@v1.0.2
  - src/SavegameBunker/Services/BackupService.cs#L862-L865@v1.0.2
---

# Layout generators

The acceptance suite builds the awkward folder layouts the engine has to survive with
`tests/SavegameBunker.Acceptance/Layouts/LayoutGenerator.cs`. Each generator writes only below a
`TempRoot` (`sbk-<8 hex>` under the temp path), and each is paired with a capability probe in
`Capabilities.cs`. A probe returns `null` when the layout can be built here, or a
`platform: <capability> <detail>` reason when it cannot; the test then calls `Assert.Skip(reason)`.
It never returns early: v1's helpers returned `false` and 32 call sites silently passed instead
(`TestFileSystem.TryDenyAccess`, `TryCreateJunction`, `TryCreateFileSymlink` at `@v1.0.2`).

Cleanup is link-safe: `TempRoot.Dispose` unlinks a junction or symlink without entering it, resets
ACLs and read-only bits, retries three times and records anything left in `Leftovers`;
the first `TempRoot.Create` in each test process runs `TempRoot.SweepStale`, which removes `sbk-<8 hex digits>` folders older than six hours that a killed host left behind (a folder that only starts with `sbk-` is left alone). A recursive delete through a
junction would delete the link's target, which is why v1's cleanup unlinked junctions first
(`TestFileSystem.RemoveJunctions@v1.0.2`).

## Layouts

| Layout | Generator | v1 risk it reproduces | Capability probe |
|--------|-----------|-----------------------|------------------|
| Junction inside or as the save folder | `Junction`, `LinkedSaveFolder(..., LinkKind.Junction)` | Backup must neither follow nor archive a junction (`tests/SavegameBunker.Tests/BackupServiceTests.cs#L491-L522@v1.0.2`); a self-referencing junction must not make the status walk loop (`tests/SavegameBunker.Tests/SaveStatusScannerTests.cs#L118-L132@v1.0.2`) | `Capabilities.Junction` |
| File symlink | `FileSymlink` | A save folder holding only a symlinked file is refused as empty, not archived empty (`tests/SavegameBunker.Tests/BackupServiceTests.cs#L525-L554@v1.0.2`); restore replaces a symlinked save file instead of writing through it (`tests/SavegameBunker.Tests/RestoreServiceTests.cs#L150-L174@v1.0.2`) | `Capabilities.Symlink` |
| Save folder that is itself a link, as a directory symlink | `LinkedSaveFolder(..., LinkKind.DirectorySymlink)` | Not the subfolder rules above: `DirectoryWalk.ForEachFile` checks every subfolder with `IsLinkDirectory` but begins at the save folder itself without checking it (`src/SavegameBunker/Services/DirectoryWalk.cs#L186-L190@v1.0.2`), so a save folder that is itself a link is read through, a limit that owner decision OD17 leaves to v2 ([Reparse points](reparse-points.md)); `ReparseFile.IsLinkDirectory` only treats real links (`LinkTarget` set) as links (`src/SavegameBunker/Services/ReparseFile.cs#L1-L31@v1.0.2`) | `Capabilities.Symlink` |
| Locked file | `LockedFile` (`FileShare.None`) | A locked source file is skipped with a warning and the archive is partial (`tests/SavegameBunker.Tests/BackupServiceTests.cs#L209-L232@v1.0.2`) | `Capabilities.FileLock` |
| Transient sharing violation | `TransientSharingViolation` (released by an event, not a timer) | v1 has no retry; the generator is kept for UD-3 (later retry work, see Known gaps) so a retry loop can be observed succeeding, and is self-tested only | `Capabilities.FileLock` |
| Writer-open file | `WriterOpenFile` (write access, `FileShare.ReadWrite`) | v1 opens sources with `File.OpenRead`, which shares only `Read` and conflicts with a writer (`src/SavegameBunker/Services/BackupService.cs#L862-L865@v1.0.2`); see Known gaps | `Capabilities.FileLock` |
| Denied save folder | `DenyRead` | A folder the process cannot list is reported separately from an empty one (`tests/SavegameBunker.Tests/BackupServiceTests.cs#L429-L451@v1.0.2`); restore aborts when the safety backup could not read every file (`tests/SavegameBunker.Tests/RestoreServiceTests.cs#L104-L125@v1.0.2`) | `Capabilities.DenyAcl` |
| Deny-read subfolder only | `DenyReadSubfolderOnly` | An unreadable subfolder still reports the files that could be read (`tests/SavegameBunker.Tests/SaveStatusScannerTests.cs#L99-L115@v1.0.2`); the parent and its siblings stay readable | `Capabilities.DenyAcl` |
| Empty subfolders | `EmptySubfolders` | A save folder whose subfolders hold no files must not read as "has files" | none (plain directories) |
| Backup root equal to the save folder | `Overlap(..., OverlapKind.Equal)` | The user's chosen folder is honoured and never archived into itself (`tests/SavegameBunker.Tests/BackupServiceTests.cs#L777-L794@v1.0.2`) | none |
| Backup root inside the save folder | `Overlap(..., OverlapKind.BackupInsideSave)` | Backup still succeeds and packs no archives (`tests/SavegameBunker.Tests/BackupServiceTests.cs#L864-L881@v1.0.2`) | none |
| Save folder inside the backup root | `Overlap(..., OverlapKind.SaveInsideBackup)` | A save folder holding only the backup folder fails and writes no archive (`tests/SavegameBunker.Tests/BackupServiceTests.cs#L832-L857@v1.0.2`) | none |
| Prefix sibling (`Backup` next to `Backups`) | `Overlap(..., OverlapKind.PrefixSibling)` | A string-prefix check calls `Backups` inside `Backup`; `PathCompare.IsSameOrInside` appends a separator first and rejects it (`tests/SavegameBunker.Tests/PathCompareTests.cs#L28-L37@v1.0.2`, `src/SavegameBunker/Services/PathCompare.cs#L36-L49@v1.0.2`) | none |
| OneDrive Files On-Demand placeholder | `CloudPlaceholder` (always throws) | A placeholder is reparse-flagged but is real save content, not a link; `ReparseFile` tells them apart by `LinkTarget` (`src/SavegameBunker/Services/ReparseFile.cs#L1-L31@v1.0.2`) | `Capabilities.CloudPlaceholder` (always a reason) |

Overlap layouts expect Phase 1 tests to pin v1's behaviour only where no decision changes it; the
tests that decision OD1 changes are tagged in the suite, not here.

Generators that change a folder they are handed by path (`DenyRead`, `DenyReadSubfolderOnly`,
`EmptySubfolders`) refuse any path outside a `sbk-*` folder under the temp path, and any path that
runs through a junction or symlink inside it, so a wrong argument
cannot deny access to real user data. The junction generator passes paths to `cmd.exe` through an
argument list and refuses a path holding a cmd metacharacter.

## Known gaps

- **OneDrive placeholder cannot be generated (UD-2).** Creating a real Files On-Demand placeholder
  needs the Windows Cloud Files API. On the research machine `CfRegisterSyncRoot` succeeded, but
  `CfCreatePlaceholders` returned `0x8007017C` for every flag combination tried, so no placeholder
  appeared. The probe therefore always returns, verbatim,
  `platform: cloud-placeholder creation unproven (CfCreatePlaceholders returned 0x8007017C in research; see docs/wiki/concepts/layout-generators.md)`,
  calls no Cloud Files API, and `LayoutGenerator.CloudPlaceholder` throws with the same text so a
  caller that forgot the probe fails instead of passing. The skip is visible in the TRX of every run.
  Generating a real placeholder is tracked as a wishlist item.
- **Writer-open versus v1's `FileShare.Read` has a generator and a self-test but no ported
  acceptance test (UD-3).** v1 reads source files with `File.OpenRead`, so a file held open by a
  writer that shares reads and writes is refused. No decision covers changing that, so a test
  asserting a different outcome would be a v2-only expectation with no decision to tag it with.
- **`TransientSharingViolation` has no consumer yet and is kept for UD-3.** It is the generator a
  later retry loop needs: it locks a file and lets go only when an event is set, so a retry can be
  seen to succeed without a timer. v1 has no retry, so nothing outside its self-tests calls it. It is
  retained on purpose rather than removed and rebuilt; the cancellation source is disposed when the
  hold is released and the event when the worker ends, so keeping it leaks nothing.
- **Symlink layouts need a privilege.** `File.CreateSymbolicLink` needs an elevated token or Developer
  Mode; without it the symlink probe returns `platform: symlink privilege not held (IOException 0x80070522)`
  and every symlink-based test skips with that reason. Junctions need no privilege on NTFS.
