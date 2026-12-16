---
phase: "5"
slug: "restore"
status: verified
threats_open: 0
asvs_level: 1
created: "2026-12-16"
---

# Phase 5 — Security

> Per-phase security contract: threat register, accepted risks, and audit trail. Trust boundaries are defined in each plan's `<threat_model>`.

## Threat Register

| Threat ID | Category | Component | Severity | Disposition | Mitigation | Status |
|---|---|---|---|---|---|---|
| T-05-01 | Tampering | RestoreRecoveryTable.Decide | high | mitigate | any Unknown presence, an invalid or conflicting journal maps to a decision whose only choice is KeepFolders, which deletes no folder (properties 2 and 8, totality test over 13608 inputs) | closed |
| T-05-02 | Tampering / data loss | silent CleanLeftover | high | mitigate | silent only in R5/R6 with S = Verified and C = Covered (property 7); trash never a source (property 6) | closed |
| T-05-31 | Data loss | deleting an aside folder that holds saves written after the safety copy | high | mitigate | one deletion rule: no silent action and no choice deletes an aside folder unless S = Verified and C = Covered (properties 5, 7 and the step sequences); the in-process check of 05-04 puts old back before the move-in (review findings 1 and 6); every sequence that deletes an aside folder re-checks it right before its first mutation, implemented by 05-09 (round 2 HIGH) | closed |
| T-05-32 | Denial of service | recovery prompts with no choice, which also block a new restore of the game | medium | mitigate | KeepFolders in every prompt (property 8); it deletes only the journal file, so every folder stays for the leftover report | closed |
| T-05-03 | Repudiation | probe pins | low | accept | pins are asserted on every CI run, so a runner change shows up as a red test with both values | closed |
| T-05-SC (05-01) | Tampering | package installs | low | accept | this plan adds no package | closed |
| T-05-04 | Tampering | RestorePlanJson.Parse | high | mitigate | strict reader: size cap, no unknown members, names must equal target + marker + id beside the target, absolute paths only; anything else is Invalid (row RJ, no mutation) | closed |
| T-05-05 | Denial of service | JournalStore.ListAsync | low | mitigate | 64 KiB cap read before parsing | closed |
| T-05-06 | Information disclosure | journal content | low | accept | the journal holds paths and ids only, in the user's own profile | closed |
| T-05-33 | Tampering / data loss | lone `.json.tmp` after a power loss | high | mitigate | a lone tmp that parses is listed Valid and recovered by its row; only a tmp the strict reader refuses is deleted silently (row RT), so a lost publish rename cannot hide a completed move-aside | closed |
| T-05-34 | Denial of service | a second restore of a target with an open journal | medium | mitigate | `CheckTargetAsync` answers OpenJournal or CannotList and the engine refuses before any mutation (05-04 step 6); KeepFolders (05-01) always lets the user end the block | closed |
| T-05-SC (05-02) | Tampering | package installs | low | accept | this plan adds no package | closed |
| T-05-07 | Denial of service | ExtractArchiveAsync | high | mitigate | per-entry expected Length in ExtractOneAsync, fail at Length + 1 bytes or on a short entry; total bounded by the inspector's declared cap; the shared CopyAsync stays unbounded so backups are not capped | closed |
| T-05-08 | Tampering | DeleteTree | high | mitigate | links removed as links (IsDirectoryLink / IsFileLink), never followed; existing junction and symlink tests stay green | closed |
| T-05-09 | Denial of service | folder-move retry | low | accept | a lasting 0x05 costs about 0.8 s before the failure is reported (spike E4 811 ms); when the probe shows an ACL denial as IOException 0x80070005, it is reported as SaveFolderInUse like a held file, recorded in the SUMMARY and as an owner assumption (05-11) | closed |
| T-05-35 | Data loss | extracted staging after a power loss | high | mitigate | every extracted file is flushed before close (BHV-RESTORE-064 grep gate); FinishRestore at R3 re-checks staging read-only before it moves it in (05-09) | closed |
| T-05-36 | Tampering / data loss | DeleteTree on a volume mount point inside the trash | medium | mitigate | IsDirectoryLink is true for a mount point, so it is removed as a link and never recursed into; a refused removal leaves a reported leftover; documented check plus a manual UAT row (05-11) | closed |
| T-05-SC (05-03) | Tampering | package installs | low | accept | this plan adds no package | closed |
| T-05-10 | Tampering | RestoreRequest.Archive | medium | mitigate | the engine uses only FullPath, checks it is a direct child of the game's archive folder and re-reads manifest and kind from disk | closed |
| T-05-11 | Tampering / data loss | swap | high | mitigate | staging verified by SHA-256 and time against the manifest before the aside; safety copy gated by RestoreGate; order pinned by call-log tests | closed |
| T-05-12 | Data loss | archives | high | mitigate | call-log test: no delete under the backup root except EnsureBackup's own staging file | closed |
| T-05-37 | Data loss | saves written between EnsureBackup and the move-aside | high | mitigate | step 16a compares the aside folder with the probe snapshot and puts it back before the move-in (BHV-RESTORE-131, four late-write rows); step 17a hashes it against the safety manifest before any delete and keeps it when the proof fails (BHV-RESTORE-147). Residual: from the hash of a file to its delete | closed |
| T-05-38 | Spoofing | an archive of another game in this game's folder | high | mitigate | step 5 refuses a manifest whose GameId differs (BHV-RESTORE-130); 05-05's inspector keeps it, 05-09 treats a mismatching safety manifest as Corrupt | closed |
| T-05-39 | Denial of service | exceptions escaping RestoreAsync during extraction | medium | mitigate | step 12 maps I/O and IsDamagedZip exceptions to codes and cleans up (BHV-RESTORE-132) | closed |
| T-05-40 | Tampering / data loss | startup recovery acting on a running restore | medium | mitigate | ActiveRestores registration from before the journal until the end (BHV-RESTORE-133); 05-09 skips registered ids | closed |
| T-05-53 | Tampering / data loss | two RestoreAsync calls for one target that bypass OperationQueue | low | accept | the engine has no lock and both can pass CheckTargetAsync; the App runs every restore through the single-slot OperationQueue, which is the lock; tests call the engine one restore at a time; an engine mutex is not added in Phase 5 (review round 2 LOW, owner decision) | closed |
| T-05-SC (05-04) | Tampering | package installs | low | accept | this plan adds no package | closed |
| T-05-13 | Tampering (path traversal) | RestoreArchiveInspector | high | mitigate | every name through ArchiveEntryPath.Validate before the question; the seam's ResolveInside stays the second line | closed |
| T-05-14 | Denial of service | declared limits | high | mitigate | 100,000 entries and 32 GiB checked first from the central directory; per-entry length bound in the extractor (05-03) | closed |
| T-05-15 | Tampering | legacy archive content | high | mitigate | staging verified by CRC-32 and length of each extracted file against the central directory before the swap (the entry stream is not CRC-checked on .NET 10, review finding 3) | closed |
| T-05-41 | Denial of service | declared sizes near long.MaxValue | medium | mitigate | the sum is checked as length > MaxTotalBytes - sum before adding; a negative length is ArchiveCorrupt | closed |
| T-05-42 | Denial of service | folder-entry flood | low | mitigate | MaxFolderEntries = 100,000 checked from the central directory | closed |
| T-05-43 | Spoofing | v2 archive of another game | high | mitigate | the inspector refuses a manifest GameId that differs from the requested game (BHV-RESTORE-088) | closed |
| T-05-SC (05-05) | Tampering | package installs | low | accept | this plan adds no package | closed |
| T-05-16 | Tampering / data loss | move-in failure | high | mitigate | Decide maps R3 to put-back and R7 to touch-nothing; the old folder is never deleted on a failure path (Task 2 row) | closed |
| T-05-17 | Data loss | leftover handling | medium | mitigate | leftovers reported, never swept; another game's siblings never named | closed |
| T-05-18 | Denial of service | cancel during the swap | low | accept | the swap is two renames and a delete; a cancel waits for it, by design (RST-13) | closed |
| T-05-44 | Tampering / data loss | folder presence read as absent on access denied | high | mitigate | FolderObserver maps access denied, a file at the path and a missing parent to Unknown (BHV-RESTORE-099); Unknown rows never mutate (05-01 property 2) | closed |
| T-05-45 | Denial of service | a journal left by a failed final delete | low | mitigate | the result is Restored, the state is row R1 and startup recovery discards it silently (BHV-RESTORE-136) | closed |
| T-05-SC (05-06) | Tampering | package installs | low | accept | this plan adds no package | closed |
| T-05-19 | Tampering (link redirection) | swap at the target | high | mitigate | re-resolve with RequireDisjointAsync right before the swap; a different target refuses (Task 2 retarget row) | closed |
| T-05-20 | Tampering | link itself | high | mitigate | call-log test: no mutating call receives the link path | closed |
| T-05-21 | Elevation of privilege | volume root target | low | mitigate | a volume root is refused before the question (no sibling to stage in) | closed |
| T-05-46 | Repudiation | misleading failure reason | low | mitigate | step 14 passes the layout error through; SaveFolderChanged only for a different target (BHV-RESTORE-105) | closed |
| T-05-52 | Repudiation | Task 1 and Task 3 proof commands | medium | mitigate | both gate runs use a temporary allowance with an empty pendingAllowedSlices, so a Restore row still reporting pending fails the task instead of passing as an allowed skip (review round 2 MEDIUM) | closed |
| T-05-SC (05-07) | Tampering | package installs | low | accept | this plan adds no package | closed |
| T-05-22 | Denial of service | older-archive search | low | mitigate | time bound plus a cap of 20 manifest reads; each read keeps Manifest.MaxBytes | closed |
| T-05-47 | Denial of service | the 1 h 1 s slack widens the search window | low | mitigate | the cap of 20 reads still bounds it; the common case (play more than an hour after the last backup) reads nothing extra (BHV-STATUS-144) | closed |
| T-05-23 | Spoofing | a crafted manifest claiming equality | low | accept | a wrong UpToDate costs nothing the user cannot see: the saves on disk are unchanged and Backup still works; the strict manifest reader is unchanged | closed |
| T-05-SC (05-08) | Tampering | package installs | low | accept | this plan adds no package | closed |
| T-05-24 | Tampering (TOCTOU) | ExecuteAsync | high | mitigate | re-read presence and the safety stamp before the first step; then, as the last read-only step before the first mutation of an action that deletes an aside folder, the aside re-check: coverage recomputed by content against the verified safety manifest; anything but Covered returns StateChanged with no mutation (BHV-RESTORE-146; review round 2 HIGH, round 5). Residual: from the hash of a file to its delete, the window the engine accepts after step 17a | closed |
| T-05-25 | Data loss | silent cleanup | high | mitigate | silent CleanLeftover only in R5/R6 with a fully verified safety archive; tests cover all non-verified states | closed |
| T-05-26 | Tampering | hand-made journal pointing elsewhere | medium | mitigate | the strict reader (05-02) only accepts names derived from the recorded target; every step path comes from those names | closed |
| T-05-48 | Data loss | silent cleanup of an aside folder holding saves the safety archive lacks | high | mitigate | coverage by content against the verified safety manifest before any delete, silent or chosen (BHV-RESTORE-139, BHV-RESTORE-148) | closed |
| T-05-49 | Tampering / data loss | recovery acting on a running restore | medium | mitigate | ActiveRestores: scan skips, execute refuses (BHV-RESTORE-142) | closed |
| T-05-50 | Spoofing | a safety archive of another game used for PutOldBack | high | mitigate | a mismatching manifest GameId makes the safety state Corrupt, which offers no PutOldBack from it (BHV-RESTORE-140) | closed |
| T-05-SC (05-09) | Tampering | package installs | low | accept | this plan adds no package | closed |
| T-05-27 | Tampering | drill paths | low | mitigate | every path the drill writes is under the test's temp world; LocalDataRoot is `<world>/local` | closed |
| T-05-28 | Denial of service | hung child process | low | mitigate | 60 s timeout, then the test kills the child and fails | closed |
| T-05-51 | Data loss | a sweep blind to saves written during the restore | high | mitigate | late-write rows in both sweeps; the invariant includes late files (BHV-RESTORE-129) | closed |
| T-05-SC (05-10) | Tampering | package installs | low | accept | no new package: the drill reuses Microsoft.Extensions.TimeProvider.Testing 10.11.1 already in Core.Tests | closed |
| T-05-29 | Information disclosure | committed docs and gate output | low | mitigate | no user path is pasted into SPEC, DECISIONS, the wiki or STATE; HResult tables carry codes only; TestResults stays untracked | closed |
| T-05-30 | Tampering | skip gate | medium | mitigate | the allowance becomes empty, so a pending Restore row can no longer pass silently | closed |
| T-05-SC (05-11) | Tampering | package installs | low | accept | this plan adds no package | closed |

## Accepted Risks Log

| Risk ID | Threat Ref | Rationale | Accepted By | Date |
|---|---|---|---|---|
| AR-01 | T-05-03 | pins are asserted on every CI run, so a runner change shows up as a red test with both values | plan-time disposition; owner has not signed | 2026-12-16 |
| AR-02 | T-05-SC (05-01) | this plan adds no package | plan-time disposition; owner has not signed | 2026-12-16 |
| AR-03 | T-05-06 | the journal holds paths and ids only, in the user's own profile | plan-time disposition; owner has not signed | 2026-12-16 |
| AR-04 | T-05-SC (05-02) | this plan adds no package | plan-time disposition; owner has not signed | 2026-12-16 |
| AR-05 | T-05-09 | a lasting 0x05 costs about 0.8 s before the failure is reported (spike E4 811 ms); when the probe shows an ACL denial as IOException 0x80070005, it is reported as SaveFolderInUse like a held file, recorded in the SUMMARY and as an owner assumption (05-11) | plan-time disposition; owner has not signed | 2026-12-16 |
| AR-06 | T-05-SC (05-03) | this plan adds no package | plan-time disposition; owner has not signed | 2026-12-16 |
| AR-07 | T-05-53 | the engine has no lock and both can pass CheckTargetAsync; the App runs every restore through the single-slot OperationQueue, which is the lock; tests call the engine one restore at a time; an engine mutex is not added in Phase 5 (review round 2 LOW, owner decision) Phase 7 obligation: the App has no restore call or OperationQueue use yet. | plan-time disposition; owner has not signed | 2026-12-16 |
| AR-08 | T-05-SC (05-04) | this plan adds no package | plan-time disposition; owner has not signed | 2026-12-16 |
| AR-09 | T-05-SC (05-05) | this plan adds no package | plan-time disposition; owner has not signed | 2026-12-16 |
| AR-10 | T-05-18 | the swap is two renames and a delete; a cancel waits for it, by design (RST-13) | plan-time disposition; owner has not signed | 2026-12-16 |
| AR-11 | T-05-SC (05-06) | this plan adds no package | plan-time disposition; owner has not signed | 2026-12-16 |
| AR-12 | T-05-SC (05-07) | this plan adds no package | plan-time disposition; owner has not signed | 2026-12-16 |
| AR-13 | T-05-23 | a wrong UpToDate costs nothing the user cannot see: the saves on disk are unchanged and Backup still works; the strict manifest reader is unchanged | plan-time disposition; owner has not signed | 2026-12-16 |
| AR-14 | T-05-SC (05-08) | this plan adds no package | plan-time disposition; owner has not signed | 2026-12-16 |
| AR-15 | T-05-SC (05-09) | this plan adds no package | plan-time disposition; owner has not signed | 2026-12-16 |
| AR-16 | T-05-SC (05-10) | no new package: the drill reuses Microsoft.Extensions.TimeProvider.Testing 10.11.1 already in Core.Tests | plan-time disposition; owner has not signed | 2026-12-16 |
| AR-17 | T-05-SC (05-11) | this plan adds no package | plan-time disposition; owner has not signed | 2026-12-16 |

## Security Audit

| Metric | Count |
|---|---|
| Threats found | 64 |
| Closed by verified mitigation | 47 |
| Accepted (logged) | 17 |
| Open | 0 |

Audit 2026-12-16 (gsd-security-auditor, ASVS 1, block on high): 46 closed, T-05-33 open (high), 17 accepted risks not yet logged. T-05-33 closed by `8f89d48`: a journal that cannot be read is `Invalid`, never `StagingOnly` (`JournalStore.cs`). The review fixes `7f1e598`..`5021d6a` landed after the audit; only T-05-33 was re-checked.
