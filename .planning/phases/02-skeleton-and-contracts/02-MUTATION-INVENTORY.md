# Phase 2: Mutation inventory

Source: plan 02-08 `## Review items`, reviewed by `/gsd-review` before execution (outcome in 02-REVIEWS.md, 02-08 section), copied verbatim at execution time. Rows are not re-derived here; a row found wrong during execution is recorded as a deviation in 02-08-SUMMARY.md.

Mutation inventory, phases 3-8 (sources: ARCHITECTURE 4.1 table and its "two corrections",
MILESTONE-CONTEXT section 3, CLAUDE.md's restore order). Every counted call is one fault-injection index.

| Mutation | Phase | Consumer | IFileOperations member | Counted |
|---|---|---|---|---|
| Catalog seed: an absent catalog gets the commented template (parent folder assumed to exist, as in v1; a missing parent is a catalog error, not a CreateDirectory) | 3 | catalog service | WriteNew | yes |
| Catalog save through a temp file | 3 | catalog service | WriteDurable (temp), then ReplaceFile; PublishNew when the catalog vanished meanwhile | yes |
| Backup archive folder | 4 | backup engine | CreateDirectory | yes |
| Staging archive with manifest | 4 | ArchiveWriter | CreateArchive | yes |
| Publish staging under the final name | 4 | backup engine | PublishNew | yes |
| Stale or failed staging cleanup | 4 | archive store | DeleteFile | yes |
| Walk, verify and hash reads | 4 | snapshot, verifier | OpenSharedRead | no |
| Safety copy before restore | 5 | restore engine through the backup engine | the backup rows above (CreateDirectory, CreateArchive, PublishNew, DeleteFile) | yes |
| Local data folders (journals, log, settings) under `AppLocations.LocalDataRoot` | 5, 7 | restore engine, FileLog, settings store | CreateDirectory | yes |
| Restore journal write and delete | 5 | restore engine | WriteDurable, DeleteFile | yes |
| Staging parent for extraction | 5 | restore engine | CreateDirectory | yes |
| Staging extraction | 5 | restore engine | ExtractArchive (one call) | yes |
| Move live aside, move staging in | 5 | restore engine | MoveDirectory | yes |
| Aside cleanup | 5 | restore engine | DeleteDirectory | yes |
| Recovery after a crash | 5 | recovery | MoveDirectory, DeleteDirectory, DeleteFile | yes |
| Settings write | 7 | settings store | WriteDurable (temp), then ReplaceFile | yes |
| File log append | 7 | FileLog | AppendLine on the unwrapped instance | not through the fault wrapper (ARCHITECTURE 4.4) |
| Archive relocation copy | 7/8 | archive relocation (F4) | CopyNew | yes |
| Archive delete from the restore picker | 8 | archive store | DeleteFile | yes |

Inventory notes after review (2026-12-10): CreateArchive stays one counted call; the manifest entry and the per-entry writes never take their own indices. Tear on PublishNew is pessimistic stress; CrashAfter is the kill oracle. ZIP entry-time tests assert through the payload time converted to local DOS digits with the 1980-2107 clamp, never against a wall-clock expectation, because ubuntu-latest runs in UTC. ExtractArchive looks entries up by exact ordinal name and refuses comparer-duplicates, so a crafted NFC/NFD pair fails closed; manifest membership (phase 5) is the real guard. Settings delete and a live-folder file move are not needed (MoveDirectory covers the folder swap).

Open questions for the reviewer:
- A4 (RESEARCH default): every member is async, with a hand-written counting decorator kept complete by a reflection guard, rather than `DispatchProxy`; the retry delay needs `Task.Delay` on a TimeProvider.
- RESEARCH Open Question D: `OpenSharedReadAsync` sits on the seam as the one uncounted member (CONT-08 names a shared-read open), although ARCHITECTURE 4.1 keeps reads off the seam; the FileShare.ReadWrite | FileShare.Delete rule then lives in one file, and `FileStream` stays banned in Core.
- RESEARCH Open Question E: CreateArchive builds the manifest through a payload callback from the packed lengths and hashes, so the manifest describes the bytes actually packed; phase 4 implements the callback.
- A source file that turns unreadable between the walk and the packing makes CreateArchive throw; the backup engine (phase 4) maps that to its outcome.
- The transient-lock HResult set starts with sharing violation and lock violation; RST-12 (phase 5) records the codes seen on windows-latest and adjusts the set. A retried call stays one counted index.
