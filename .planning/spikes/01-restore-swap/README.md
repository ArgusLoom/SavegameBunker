# Spike 01: restore swap mechanics

**Date:** 2026-12-10, before Phase 3 (ROADMAP: the Phase 5 swap spike was pulled ahead).
**Question:** Does the Phase 2 contract (`IFileOperations`, `PhysicalFileOperations`) carry the
Phase 5 swap on a real NTFS volume, and which HResults does Windows actually return?
**Run:** `dotnet run -c Release` in this folder (Windows, NTFS, not elevated). Raw output:
`spike-output.txt`. The project is not in the solution or in CI and imports none of the repository
props.

## Verdict

The contract holds. No `IFileOperations` member is missing or wrongly shaped. Phase 5 needs two
adjustments. Neither one changes an interface.

## Observations

| # | Scenario | Result |
|---|----------|--------|
| E1 | Plain swap: move aside, move in, delete aside | OK in about 10 ms; no leftovers |
| E2 | Save folder is a junction; swap at `GetFinalPathNameByHandle` target | OK; the link stays a link and reads the new saves |
| E2 | Same, v1 style: move at the link path | Moves the link itself (v1 defect D5 confirmed in passing, OD17: no v1 fix) |
| E2 | Save folder is a directory symlink | Not run: `mklink /D` needs the symlink privilege. windows-latest runs elevated, so the KNOW-08 generator covers it in Phase 5 |
| E3 | A file in the live folder is open, any share mode, **including `ReadWrite \| Delete`** | Move aside fails at once: `IOException` **0x80070005** (not `UnauthorizedAccessException`) |
| E3b | Same, but the lock is released 300 ms later (an antivirus scan) | Fails at once with 0x80070005. The current retry set (0x20, 0x21) never retries it |
| E4 | A process has its working directory in the live folder (a terminal) | 0x80070020, retried 5 × 200 ms, then fails after about 810 ms |
| E4b | `FileSystemWatcher` on the live folder (sync clients, launchers) | Does not block the move |
| E4c | A save file is memory-mapped | 0x80070005, at once |
| E5 | The game recreates the live folder between move aside and move in | Move in fails with **0x800700B7** (ERROR_ALREADY_EXISTS); the disk holds live + old + new |
| E6 | Delete aside: read-only file, read-only folder, hidden file, junction to other data inside | OK; the junction is removed as a link and the other data stays intact |
| E6 | Delete aside while its first file is open | 0x80070020 after the retries; nothing deleted |
| E6c | Delete aside while a **later** file is open | 0x80070020; **`save.dat` is already gone, `sub/slot1.dat` remains: the aside folder is half deleted** |
| E7 | Journal via `WriteDurableAsync` (2 KB, flushed) | About 5–9 ms |

## Consequences for Phase 5

1. **Put 0x80070005 in the bounded retry set of `MoveDirectoryAsync`** (RST-12). A held file inside
   the folder shows up as ACCESS_DENIED, whatever the share mode. Without this, a passing antivirus
   lock fails a restore at once (E3b). `PITFALLS.md` P-04 predicted this, and it is now measured. The
   cost is a real permission error that fails after about 0.8 s instead of at once. Map the error by
   `HResult & 0xFFFF`, never by exception type. The text for a lasting 0x5 or 0x20 on move aside
   reads "Close the game, or anything else using this folder, and try again".
2. **A failed delete of the aside folder leaves a half-deleted folder under the same name (E6c).**
   The journal is write-once, so the disk cannot tell a complete `-restore-old-<id>` from a
   half-deleted one. Never offer "Put old saves back" from an old folder in the `live + old` state
   (RST-07, RST-08); `PITFALLS.md` M-07 currently says the opposite. Recommended fix: before
   deleting, rename the aside folder to `<save>.savegamebunker-restore-trash-<id>` as one more
   counted `MoveDirectoryAsync`. Then a folder named `-old-` is always complete, and a `-trash-`
   folder is only ever cleaned up, never restored from. The state table gets a `trash` column.
3. **The `live + old + new` row is reached through 0x800700B7 on move in (E5).** It is the
   documented "touch nothing, report" state. The fault wrapper can inject it as the research
   suggests, and the spike shows the real code to inject.
