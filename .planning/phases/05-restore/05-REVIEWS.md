---
phase: 5
reviewers: [claude, grok, round3]
reviewed_at: 2026-12-12T04:11:52Z
plans_reviewed: [05-01-PLAN.md, 05-02-PLAN.md, 05-03-PLAN.md, 05-04-PLAN.md, 05-05-PLAN.md, 05-06-PLAN.md, 05-07-PLAN.md, 05-08-PLAN.md, 05-09-PLAN.md, 05-10-PLAN.md, 05-11-PLAN.md]
models:
  claude: "unknown"
  grok: "unknown (run by the owner, round 2)"
  round3: "not stated (run by the owner, round 3, targeted at 05-01, 05-07, 05-09)"
model_sources:
  claude: "unknown"
  grok: "owner-reported"
  round3: "owner-reported"
refused_reviewers:
  qwen:
    estimated_tokens: 86254
    cap: 85196
    cap_source: context-window
---

# Cross-AI Plan Review — Phase 5

> **Not a true cross-AI review.** The two external lanes on this host could not run. Codex
> (codex-cli 0.177.1) rejects every model the ChatGPT account was asked for ("model is not
> supported when using Codex with a ChatGPT account"), and Qwen's free OAuth tier was
> discontinued on 2026-04-15 (its lane was also refused for the prompt cap). The only review
> below comes from a separate headless Claude session, which is the same model family as the
> planner. The ROADMAP Process step "Cross-AI plan review before execution" is therefore only
> partly met; the owner decides whether this review suffices or a second-family review runs first.

<!-- gsd:plan-revision-conflicts:begin -->
## Plan-Revision Conflicts
<!-- gsd:plan-revision-conflicts:end -->

## Claude Review (round 1, 7b71e84; incorporated in 27abfc1 and 25feb33)

# Phase 5 (Restore) plan review

**Basis:** I read all 11 plans and checked them against the Core sources, the fault harness, the status engine and the acceptance contract. I ran no build or tests. `Plan:NN` means a line in that section's plan file. Claims that rest on .NET or Windows knowledge, not this repo, are marked **[external]**.

## 05-01

**Summary:** This is a strong specification. The table is total and comes before the code, and the silent rows are narrow. Two assumptions are weaker than stated: that a verified safety archive equals the old folder, and that "preserve and report" is an acceptable end state when the engine also refuses every later restore.

**Strengths**
- All 16 present/absent combinations are listed. The count 4 × 2 × 81 × 7 = 4536 is correct.
- "New is trusted only when old exists without live" holds. `FinishRestore` moves staging in only at R3 (Plan:144, property 5 at :208).
- Every step sequence can restart from any prefix, including `PutOldBack`@R3, which passes through R2.
- Trash is never a source (property 6), and the source of `PutOldBack` is explicit in the decision.

**Concerns**
- **HIGH: dead-end rows block the game.** R7, R11, R12 and the unverified R8, R9 and R10 offer no choice and keep the journal (Plan:167-173).
  - 05-04 then refuses any restore while a valid journal names the target (05-04-PLAN.md:96).
  - R7 is the likely row if a game or sync client recreates the folder after a crash. The user can only escape by editing folders by hand.
- **HIGH: `Verified` does not prove that old is covered.** Silent R5/R6 cleanup requires S = Verified, which proves the ZIP is intact. It does not prove the ZIP holds what is in `-old-` (see 05-04, first concern).
- **MEDIUM: R5/R6 unverified offers only `FinishRestore`** (Plan:165-166). That deletes the old saves exactly when the safety archive is bad or missing. There is no "keep the folder and forget the journal" choice.
- **MEDIUM: RT's reasoning fails after a power loss.** RT deletes `.json.tmp` because "no restore mutation ever ran" (Plan:181).
  - The publish is a rename that nothing flushes. The journal and the saves can be on different volumes, so their metadata has no shared ordering **[external]**.
  - A completed aside next to a lone `.json.tmp` is therefore possible, and RT would delete the only recovery record.
- **LOW: assumption A3 is probably wrong [external].** `Directory.Move` (used at `PhysicalFileOperations.cs:188`) reports access denied as `IOException` 0x80070005, not `UnauthorizedAccessException`. The probe will correct the pin, but a permanent ACL denial then looks the same as a held file.
- **LOW: the Task 3 fallback cannot pass.** The action allows "windows-latest not reached" (Plan:305), but the verify command demands `success` (Plan:309).

**Suggestions**
- Add a journal-only choice, such as `KeepFolders`, to R5 to R7, R11, R12 and the unverified R8 to R10.
- Add an input for "old matches the safety manifest", and require it for silent R5/R6.
- For RT, parse the tmp file. If it is valid and its old, staging or trash folder exists, treat it as a published journal.

**Risk: MEDIUM.** The structure is sound, but these gaps are cheapest to fix before any code exists.

## 05-02

**Summary:** A good write-once journal with a strict reader and derived names. The contracts are settled early enough for the later plans.

**Strengths**
- `WriteDurableAsync` followed by a no-overwrite publish means a killed process never leaves a visible half journal.
- Names must equal target + marker + id, so a hand-made journal cannot point recovery at arbitrary siblings.
- Using `LocalDataRoot` keeps the five-parameter `Create` that `CompositionTests.cs:19` pins.
- The new third parameter of `Restored` breaks nothing. No Core test constructs that case.

**Concerns**
- **MEDIUM: publish durability is overstated.** The content is flushed, but the rename is not. RST-06 requires the journal "flushed to disk before the first mutation" (`REQUIREMENTS.md:88`).
- **MEDIUM: conflicting journals escape the restore refusal.** Two valid plans for one target become `Conflicting` (Plan:141), while 05-04 step 6 refuses only for a *valid* journal. The worst state therefore permits a new restore.
- **LOW: one empty-folder case is not recorded.** `LiveExistedBefore` = true with no safety archive means the live folder was empty. R5 then prompts where silent cleanup would be safe.

**Suggestions**
- State the rename limitation, and pair it with the RT change in 05-01.
- Expose one `JournalStore` query, "does anything block this target?", that covers Valid, Conflicting and an unreadable listing.

**Risk: LOW to MEDIUM.**

## 05-03

**Summary:** The right seam changes in the right place. The retry set is scoped to folder moves, and extraction becomes bounded. Durability of extracted files is missing.

**Strengths**
- The cited retry sites and the IN-04 defect match the code.
- `ReparseRules.IsDirectoryLink` already separates links from cloud folders (`ReparseRules.cs:43-45`), so the `DeleteTree` fix reuses a tested rule.
- The per-entry length check closes the lying-size deflate bomb.

**Concerns**
- **HIGH: extracted files are never flushed.** The only `Flush(flushToDisk: true)` helper is at `PhysicalFileOperations.cs:342`. `ExtractOneAsync` (:555-566) does not use it.
  - After a power loss, staging that was "verified before the aside" may hold unwritten data **[external]**.
  - `FinishRestore`@R3 moves that staging in without checking it again, then deletes the old folder.
- **MEDIUM: the extractor's own archive open is left alone.** It uses `FileShare.Read` with no retry (:267). Inspection goes through `ArchiveOpener`, which retries locks (`ArchiveOpener.cs:34-37`). A sync client can therefore pass inspection and fail extraction.
- **LOW:** a permission denial costs about 0.8 s and is then reported as `SaveFolderInUse`, which is the wrong advice for the user.

**Suggestions**
- Flush each extracted file before closing it.
- Open the archive for extraction with the same share mode and lock retry as `ArchiveOpener`.

**Risk: MEDIUM.**

## 05-04

**Summary:** The order is right and is pinned by a call log. This plan also holds the most serious data-loss window in the phase, and it misses one explicit requirement.

**Strengths**
- Everything before the question only reads. Decline is tested against the archive and journal folders.
- The null-root guard before `RequireDisjointAsync` is needed, because that method throws on a null root.
- The probe reuses EnsureBackup's failure shape, so callers have one mapping.
- The "no archive delete" assertion covers every logged call.

**Concerns**
- **HIGH: saves written after the safety copy are lost.** EnsureBackup is step 10 and the aside is step 16 (Plan:100-106). Extraction and verification run in between, possibly for minutes.
  - Step 14 re-resolves only the path, not the content. Anything the game or a sync client writes in that window goes into `-old-`, which step 18 deletes.
  - Worst case: EnsureBackup returned `NothingToProtect`, so no copy exists at all.
- **HIGH: the manifest's game identity is never checked.** RST-03 requires it (`REQUIREMENTS.md:85`). No plan mentions it, and Core reads `Manifest.GameId` only to serialize it (`ManifestJson.cs:68`). Another game's archive copied into this game's folder passes containment and replaces the saves.
- **MEDIUM: exact time equality is a hard failure** (Plan:133). A save volume with coarser timestamps, such as exFAT or FAT32 **[external]**, would refuse every archive made on NTFS.
- **MEDIUM: exceptions can escape the boundary.** The model filter catches only `IOException` and `UnauthorizedAccessException` (Plan:111). The extractor also throws `InvalidDataException` and `ArgumentException`.
- **MEDIUM: progress repeats.** Step 10 passes `progress` straight to EnsureBackup, which reports `Walking` itself and sends a final `Publishing` event (`BackupEngine.cs:154`, `:252`). That contradicts "once each" (Plan:35).
- **MEDIUM: step 6 ignores two cases.** It handles neither `Conflicting` entries nor `Readable = false`.
- **LOW: links inside the save folder vanish unreported.** The walker skips them without a note (`SnapshotWalker.cs:108-111`), so the safety copy counts as complete while the swap deletes the link. BHV-RESTORE-004 accepts this, but the user is not told.

**Suggestions**
- After the aside, walk `-old-` and compare it with the safety manifest, or require it to be empty for `NothingToProtect`. On a mismatch, put it back, or keep it as a named leftover.
- Refuse a manifest whose `GameId` differs, with its own code. Decide what happens to an archive whose game id was changed on purpose.
- Fail on content differences, and tolerate or only note time differences.
- Relay EnsureBackup's progress, and add `ArchiveOpener.IsDamagedZip` to the exception mapping.

**Risk: HIGH** until the first two concerns are closed.

## 05-05

**Summary:** Thorough treatment of untrusted input, with a good split between definitive and inconclusive verdicts. The legacy verification does not do what the plan claims.

**Strengths**
- Limits are checked first, from the central directory, without reading any payload.
- Inconclusive inspection is repeated before the journal is written, which BHV-RESTORE-026 needs.
- Reusing `CheckMembership` avoids a second membership rule.

**Concerns**
- **HIGH: legacy verification cannot catch a flipped byte.** `VerifyLegacyAsync` hashes the entry stream and compares it with the file extracted from the same stream (Plan:107).
  - A flipped byte in a stored entry gives equal hashes. The repo itself notes that .NET does not check the CRC on read (`ArchiveVerifier.cs:22-23`).
  - The Task 3 row (Plan:170) and BHV-RESTORE-086 are therefore false, and a damaged v1 archive would be swapped in.
- **MEDIUM: the entry cap counts the app's own manifest.** "More than 100,000 non-directory entries" (Plan:28) refuses a v2 archive with exactly 100,000 saves.
- **MEDIUM: backups have no matching cap.** Core contains no such limit today, so a larger folder gets a "Verified" safety copy that recovery's inspector would then refuse.
- **MEDIUM: summing declared lengths can overflow.** ZIP64 sizes can push a `long` sum negative and past the 32 GiB check, or throw if arithmetic is checked.
- **LOW:** folder entries are not capped. A file `a` next to `a/b` is not refused before the question.

**Suggestions**
- Compute CRC-32 over the entry bytes and compare it with `ZipArchiveEntry.Crc32`. This needs no package.
- Exclude `.savegamebunker/` from the count, stop summing once the cap is passed, and cap total entries.
- Decide how restore treats a live folder that is over the limits, before the question.

**Risk: MEDIUM to HIGH**, because of the legacy gap.

## 05-06

**Summary:** Sending in-process failures through `Decide` is the right design, and the failure rows are concrete. Several tests cannot be built as written.

**Strengths**
- The engine and startup recovery share one decision, and R7 is the tracer.
- The rows for `LiveExistedBefore` = false are separated and fully specified.
- Leftovers are reported, never swept, and another game's siblings are excluded.

**Concerns**
- **MEDIUM: two observers disagree.** This plan uses `Directory.Exists` plus a parent check (Plan:105). That call returns false, without throwing, for access denied and for a file at the path. Both would read as Absent. 05-09 defines them as Unknown (05-09-PLAN.md:116).
- **MEDIUM: some cancel rows cannot be built.** `CancelAfter` applies only to counted mutating calls (`FaultInjectingFileOperations.cs:25-26`). `OpenSharedReadAsync` takes no index (:215-224). "The probe's last open" and "after the verification read" (Plan:166) therefore cannot fire.
- **MEDIUM: a failed extraction has no row.** Disk full and damaged deflate data are the most likely real failures, yet only verification failure is listed.
- **MEDIUM: a failed journal delete after a good swap is unspecified.** The wrapped range includes step 19. The result should be `Restored`, and the stale journal must not block the next restore.
- **LOW:** what happens when `confirm` or `onSwapBegin` throws is undefined.

**Suggestions**
- Put one shared folder observer, based on `File.GetAttributes`, in its own type and use it in both plans.
- Add a read hook to the test wrapper, or cancel from a progress callback.
- Add rows for extraction failure and journal-delete failure.

**Risk: MEDIUM.**

## 05-07

**Summary:** This closes v1's link defect properly and turns the inherited contract into the main proof.

**Strengths**
- The re-resolve is real. `BoundedCanonicalizer` keeps no cache of results and calls the canonicalizer each time (`BoundedCanonicalizer.cs:47-51`).
- The call-log rule that no mutating call sees the link path is a strong, cheap check.
- Contract files are off limits, and a git check confirms it.

**Concerns**
- **MEDIUM: the re-resolve checks identity, not content.** It is the natural place for the missing check from 05-04.
- **LOW: any failure becomes `SaveFolderChanged`** (Plan:76-77). If the backup drive is unplugged, the layout check fails and the user is told their save folder moved.
- **LOW: the "last verification-side call" is really the extraction.** Verification makes no counted call, so the retarget happens before verification. The test still works, but its description is wrong.
- **LOW: the mapping omits some codes.** `BackupRootUnavailable`, `RestoreInterrupted`, `SaveFolderNoSibling`, `SaveFolderParentMissing` and `SaveFolderChanged` have no target, so they would throw.

**Suggestions**
- Pass the original layout error through, and use `SaveFolderChanged` only for a different target.
- Complete the mapping table.

**Risk: LOW to MEDIUM.**

## 05-08

**Summary:** A small, useful change with a sensible read cap. The time bound is less precise than the plan assumes.

**Strengths**
- The optional fourth parameter keeps existing `StatusVerdict` construction compiling.
- The search runs only after a mismatch, and the known limits are written down.

**Concerns**
- **MEDIUM: `Instant` is too coarse for the skip rule.** It comes from a name stamp with whole-second precision (`ArchiveName.cs:47`).
  - A save written at 10:00:00.7 and backed up at 10:00:00.9 gives an instant of 10:00:00. The right archive is then skipped and the game reads Changed.
  - Ambiguous autumn hours resolve to the earlier instant (`ArchiveInstant.cs:30-32`), which can skip it by an hour.
- **LOW: the tracer may fail for clock reasons.** Core tests use a fake clock while real files get real write times. Unless the test sets file times, every archive looks older than the saves.

**Suggestions**
- Add slack to the bound (one hour plus one second), or drop it and rely on the 20-read cap. Dropping it also means changing the "zero extra reads" truth.
- Set file times explicitly in the tracer.

**Risk: LOW.** A miss costs one extra backup.

## 05-09

**Summary:** Good separation between catalog-free recovery and the catalog-based leftover report. The re-read before acting is right. Coordination with a running restore is missing.

**Strengths**
- The expensive safety verification runs only when it can change the decision.
- `StateChanged` with no mutation handles changes between the prompt and the action.
- A throwing `ArgumentException` for a disallowed choice separates caller bugs from disk states.

**Concerns**
- **MEDIUM: nothing stops recovery during a live restore.** `OperationKind.Recovery` exists (`OperationContracts.cs:32`), but the plan never requires it. A scan during a restore sees R1 or R2, and the silent action would delete the active journal or staging.
- **MEDIUM: the safety archive's game identity is unchecked here too**, so `PutOldBack` inherits the gap from 05-04.
- **MEDIUM: v1 leftovers beside a link are missed.** v1 moved the link itself, so its leftovers sit beside the link path. The scanner looks only beside the resolved target (Plan:185), which falls short of RST-10.
- **MEDIUM: long actions are silent and cannot be cancelled.** `PutOldBack` from the safety archive can extract many gigabytes. `ExecuteAsync` has no progress parameter and checks the token only before the first step.
- **LOW: the R10 rows contradict each other.** Plan:147 offers `PutOldBack` at R10 when Verified. Plan:149 lists R10 among the rows with no choice.
- **LOW: `PutOldBack`@R10 deletes the trash first.** It removes a possible last copy before the replacement has been extracted.

**Suggestions**
- Require scan and execute to run as a queued `Recovery` operation, and test that.
- Scan beside both the catalogued path and the resolved target.
- Add progress, and allow cancel until the move-in.
- At R10, extract and verify first, then delete the trash. This needs a table change, because it passes through R12.

**Risk: MEDIUM.**

## 05-10

**Summary:** The strongest proof in the phase. A real process death plus full sweeps is the right standard, but some expectations are wrong and the longest recovery path is not swept.

**Strengths**
- `Environment.FailFast` in a separate process tests what an in-process simulation cannot.
- The pinned call sequence makes any new mutating call fail the sweep.
- The invariant is stated in terms of data, not status codes.

**Concerns**
- **MEDIUM: a stated truth is false.** "With no live folder, every crash index lands in R8 or R9" (Plan:36, :147). After the move-in the live folder exists, so the row is R1. A torn journal write gives RT, and a torn publish gives RJ.
- **MEDIUM: `PutOldBack` from the safety archive is not swept.** The list covers only R3 and R4 (Plan:29). The R8, R9 and R10 sequences are the longest and include an extraction.
- **MEDIUM: the sweep cannot see the 05-04 window.** No scenario writes to the live folder between EnsureBackup and the aside, so the suite passes while that data is lost.
- **LOW: process death is not power loss.** Neither the drill nor the sweep exercises unflushed data. The plan should say so.
- **LOW:** the drill takes a role such as `move-in`, but `RunAfter` needs an index. The dry run that maps one to the other is not described.

**Suggestions**
- Correct the expected rows to R1, R8, R9, RT, RJ or no journal.
- Add sweeps for `PutOldBack` at R8, R9 and R10.
- Add a late-write scenario with `RunAfter` on the extraction, and assert that the new file survives.

**Risk: MEDIUM.**

## 05-11

**Summary:** A solid exit plan. It makes the gate strict and records defaults for the owner.

**Strengths**
- An empty allowance turns any pending Restore row into a failure.
- Each owner assumption comes with its alternative.
- The plan checks that `legacy/`, the V1 suite and CI are unchanged.

**Concerns**
- **MEDIUM: the exit gate would not notice the HIGH findings.** The inherited contract has no row for game identity, late writes or a damaged legacy payload. A green suite is not enough evidence for RST-03.
- **LOW: the ROADMAP goal conflicts with D-10.** It still says "v1 is then retired" (`ROADMAP.md:332`), while `legacy/` stays until Phase 9.
- **LOW:** `REQUIREMENTS.md` still lists the RST items as pending, and no plan names that file.

**Suggestions**
- Add a requirement-to-test check for each clause of RST-03 before closing.
- Correct the ROADMAP goal, and update the requirement statuses.

**Risk: LOW.**

---

## Cross-plan assessment

**Dependencies and scope.** The wave order is sound, and I found no cycle. 05-07 and 05-09 share a wave but avoid each other's files. I found no scope to cut.

**Does the phase meet its goal?** Not yet. The swap order itself is safe against a process kill. The remaining loss paths come from what the plans assume about the content being swapped.

### Fix before execution

| # | Finding | Plans to change |
|---|---------|-----------------|
| 1 | Saves written after the safety copy are deleted with the old folder | 05-01, 05-04, 05-09, 05-10 |
| 2 | Manifest game identity (RST-03) is not checked anywhere | 05-04 or 05-05, 05-09 |
| 3 | Legacy verification compares a stream with itself | 05-05 |
| 4 | Extracted files are not flushed, yet R3 trusts them later | 05-03, 05-09 |
| 5 | Rows with no choice block further restores of that game | 05-01, 05-04, 05-09 |

Findings 1 and 5 change the recovery table, so they should go through 05-01 first, as its own rule requires.

### Overall risk: HIGH as written, MEDIUM once the five are fixed

The architecture, ordering and test method are well above average for this kind of feature. The rating reflects that this is the app's one destructive operation, and that findings 1 to 4 can lose or corrupt saves while every planned test passes.

### Open questions I could not settle
- Whether `IsDirectoryLink` returns true for a volume mount point inside a save folder. If it does not, the 05-03 recursion could delete into another volume. Add a test or a documented check.
- The exact exception types on `windows-latest`. The 05-01 probe will answer this.

---

## Grok Review (round 2, at 25feb33)

Verdict: **ready after fixes**.

Reviewed at `25feb33` (fast-forward of `origin/dev/refactoring`; local was 11 behind `686da7f`). Round-1 dispositions were re-checked against the tree and are not repeated unless the fix is incomplete. One HIGH, two MEDIUM. No locked OD is re-opened.

### 05-01

**Summary.** The table is still the right specification: pure `Decide`, 13608 inputs (4 × 2 × 3^4 × 7 × 3), trash never a source, silent cleanup only for R5/R6 when Verified and Covered. One arm is looser than the rule it was added to enforce.

**Strengths.**
- Row classification matches the roadmap rule (new trusted only when old is present and live is absent). R7 is touch-nothing.
- `KeepFolders` on every prompt removes the dead-end block from round 1.
- Property 12 normalizes `C` so a caller cannot smuggle `Covered` when it does not count.

**Concerns.**
- **MEDIUM — `NotChecked` may delete an aside folder that `NotCovered` may not.** `05-01-PLAN.md:218` and the R5/R6 behavior at `:323`: Verified + `NotCovered` offers only `KeepFolders`; every other state, including Verified + `NotChecked`, offers `FinishRestore`. `FinishRestore` at R5/R6 deletes the aside folder. `NotChecked` is exactly the case where a file could not be read (`:238`), so the archive has not been shown to hold it. Round-1 finding 6 is incomplete here: the known-bad folder is protected and the unread folder is not. In-process, an unreadable walk puts the folder back (05-04 step 16a); recovery offers to delete it.

**Suggestions.**
- For R3/R5/R6, treat `NotChecked` like `NotCovered`: no `FinishRestore`, no silent `CleanLeftover`. `KeepFolders` still ends the block. Say so in property 5.

**Risk.** MEDIUM until that arm changes. The rest of the table can be implemented as written.

### 05-02

**Summary.** Journal shape, strict reader, and `CheckTargetAsync` match the code that already exists. No fresh defect.

**Strengths.**
- `RestoreRequest` / `RestorePrompt` still take `ArchiveName` (`IRestoreEngine.cs:15` and `:20`). The plan's HEAD counts are right, and no other `src` file constructs them.
- A lone parseable `.json.tmp` counted as Valid matches a publish that is a same-directory rename (content flushed, directory entry not). Refusing `LiveExistedBefore == false` with a non-null safety path keeps NothingToProtect journals coherent.
- `CheckMembership` is `private static` at `ArchiveVerifier.cs:151`; widening it to `internal` is the right reuse.

**Concerns.** None new.

**Suggestions.** None.

**Risk.** LOW.

### 05-03

**Summary.** The seam changes land on the calls that are actually unbounded, unflushed, or over-broad. The retry split is right.

**Strengths.**
- `ExtractArchiveAsync` opens with `FileShare.Read` (`PhysicalFileOperations.cs:267`); `OpenSharedReadStream` already uses `ReadWrite | Delete` (`:335`). The grep gate HEAD=1 is real.
- `ExtractOneAsync` (`:555-565`) neither flushes nor bounds. `CopyAsync` (`:568-579`) reads until EOF. `FlushToDiskAsync` already exists (`:341`). Three `FlushToDiskAsync` hits today; the `>= 4` gate is the right one.
- `DeleteTree` treats every reparse point as a link (`:383-386`). `ReparseRules.IsDirectoryLink` (`ReparseRules.cs:43-45`) is the existing cloud-vs-link test. The file's own comment (`:9-11`) already says `IO_REPARSE_TAG_MOUNT_POINT` resolves, so the mount-point note matches the code, and the UAT row is the right place for the untestable case.
- Sharing the `{0x20, 0x21}` set across delete and packing is required. A directory-move `0x05` must not be added to `RetryOnLockAsync`'s only set (`:37-41`, `:359`).

**Concerns.**
- **LOW.** `CopyAsync` is also the packer (`:548`). A length cap added inside it would bound backups.

**Suggestions.**
- Stop at `Length + 1` only in `ExtractOneAsync`. Leave `CopyAsync` shared and unbounded.

**Risk.** LOW.

### 05-04

**Summary.** The engine order is load-bearing and the call-log test is the right proof. The empty-folder pin added in `25feb33` matches `Diff`.

**Strengths.**
- `DiffResult.Added` is both new files (`Diff.cs:106`) and new empty directories (`:128`). Counting an `Added` path only when `Snapshot.Files` holds it is the correct reading of step 16a, including "late delete leaves an empty subfolder".
- Game-id check, probe-before-`EnsureBackup`, journal after `EnsureBackup`, and no archive delete are the OD13/OD20 order. `OperationQueue` is single-slot (`OperationQueue.cs:9`), so the app path does not run two restores at once.

**Concerns.**
- **LOW.** The "single-slot queue" sentence is not an engine invariant. `RestoreAsync` publishes the journal only after `EnsureBackup`. Two direct callers (tests, a future host) can both pass `CheckTargetAsync` and both move the same target. The queue is what prevents that, and only when the host uses it.

**Suggestions.**
- Keep the truth, but name the queue as the lock. Do not add an engine mutex in this phase.

**Risk.** LOW.

### 05-05

**Summary.** Limits-first, fail-closed inspection, and legacy CRC against the central directory are the right shape. `ZipArchiveEntry.Crc32` is the central-directory value; comparing it to the extracted file is independent of the entry stream .NET just inflated.

**Strengths.**
- Own archives write directory entries only for empty directories (`PhysicalFileOperations.cs:229-232`), so a file `a` beside a file `a/b` is not a normal v2 layout. The behavior row (`05-05-PLAN.md:157`) names two file entries.
- Backslash names validate as separators (`ArchiveEntryPath.cs:77`). Refusing a raw `FullName` that differs from its ZIP spelling is what stops BHV-RESTORE-017 from succeeding. The extractor already maps `\` to `/` (`PhysicalFileOperations.cs:280`).

**Concerns.**
- **LOW.** The action text (`05-05-PLAN.md:169`) says "a file path that is a folder prefix of another entry". Implemented over every entry, a directory entry `sub/` plus `sub/file.dat` (7-Zip and similar) is refused before the question. The must-have at `:31` already says "file entry"; the task sentence does not.

**Suggestions.**
- One Usable row: directory entry `sub/` plus file `sub/file.dat`. Clash stays "two file entries".

**Risk.** LOW.

### 05-06

**Summary.** Mapping swap failures through `Decide`, and one `FolderObserver` based on `GetAttributes`, closes the `Directory.Exists` hole (access denied and a file-at-the-path both look absent). No fresh defect.

**Strengths.**
- `FaultPlan.OnRead` is specified in 05-03 before these cancel rows, and verification reads are uncounted `OpenSharedReadAsync`. The rows are buildable.
- Trash-delete failure returns `Restored` with a leftover and drops the journal. That matches RST-12 and does not offer the trash folder as a source.
- `LiveExistedBefore == false` landing in silent `CleanStaging` (R8 or R2) does not touch a folder the game created at the target.

**Concerns.** None new.

**Suggestions.** None.

**Risk.** LOW.

### 05-07

**Summary.** Link swap at the canonical target, re-resolve before the move, and the V2 driver flip are the phase's acceptance proof. The proof command does not check what it claims to check.

**Concerns.**
- **MEDIUM — the Restore slice can stay pending and the task still goes green.** Acceptance (`05-07-PLAN.md:194`) requires zero pending. `fails_when` (`:190`) says `check-test-skips` reports any `pending:` skip. The script does not. A `pending:` skip whose slice is listed is counted as a successful skip (`scripts/check-test-skips.ps1:185-191`). `scripts/skip-allowance.json:1` is `{ "pendingAllowedSlices": ["Restore"] }` until 05-11. `dotnet test` treats a pending skip as success. Task 3 can close with Restore rows still `Pending.Op`.

**Strengths.**
- Step 14 keeping the layout error, and `SaveFolderChanged` only on a different canonical path, matches `LayoutChecker` (a missing backup root is not a moved save folder).
- The driver mapping is a closed table; an unmapped code throws, which is the existing backup-driver habit.

**Suggestions.**
- In the 05-07 verify command, pass an allowance whose `pendingAllowedSlices` is `[]` (do not edit the committed file yet if 05-11 owns that), or fail the task when the trx still contains `pending:`.

**Risk.** MEDIUM. Caught again at 05-11 only if that plan is actually reached with the empty allowance.

### 05-08

**Summary.** The older-archive search matches how instants are actually stored. The slack is not decorative.

**Strengths.**
- A parsed v2 name gets `Instant` from `ArchiveInstant.FromLocalStamp(name.TakenAt, zone)` (`ArchiveStore.cs:403-411`), not from manifest `createdUtc`. The format is whole seconds (`ArchiveName.cs:17`, `TimestampFormat` `yyyy-MM-dd_HHmmss`). An ambiguous autumn hour resolves to the earlier instant (`ArchiveInstant.cs:9-12`, `:30-31`); a skipped spring hour is moved forward (`:25-28`), which only adds extra reads. `Instant + 1h 1s` matches that error. The comment at `ArchiveInstant.cs:4-5` (v2 instant is `createdUtc`) is stale; do not "simplify" the slack because of it.
- `StatusEngine` today returns `UpToDate` with only `newest.TakenAt` (`StatusEngine.cs:148`). `MatchedArchive` is a real gap, and the search runs only after the baseline misses.

**Concerns.** None new. FAT/exFAT exact-time status miss is already an honest limit: the verifier allows 2s, the status compare does not.

**Suggestions.** None.

**Risk.** LOW.

### 05-09

**Summary.** Recovery that does not take a catalog, re-checks staging before `FinishRestore` at R3, and skips `ActiveRestores` is the right facade. The execute re-read does not protect the aside folder the table just made conditional.

**Strengths.**
- `FinishRestore` at R3 re-verifies staging against `plan.ArchivePath` before the move. That is the testable half of the power-loss story (flush is 05-03).
- A safety manifest whose game id differs is `Corrupt`, so `PutOldBack` from the archive is not offered.
- `KeepFolders` deletes one journal file. Combined with `CheckTargetAsync`, a conflicting or torn journal is not a permanent block.
- Looking beside the cataloged path as well as the canonical target is what v1 leftovers need (v1 moved the link).

**Concerns.**
- **HIGH — the re-read misses the bytes `CleanLeftover` / `FinishRestore` are about to delete.** `05-09-PLAN.md:33` and Task 2 re-read the four presences plus the safety archive's length and last-write time. They do not re-walk or re-hash the aside folder. T-05-24 claims that re-read closes the TOCTOU. It does not. Assess can return R5/R6 `Covered`; a file then appears in `-old-` or `-trash-` (the parent may be a synced folder; the prompt is the long window). Presence stays `Present`, the zip stamp is unchanged, `Execute` does not return `StateChanged`, and the delete runs. That file is not in the safety archive. This is round-1 finding 6 again, one step later. Silent cleanup has a short window; the prompted click does not.

**Suggestions.**
- Before any action that deletes O or T, recompute coverage (or at least a metadata walk). Any added or unreadable file → `StateChanged`, no mutation. R3's staging re-check stays as specified.

**Risk.** HIGH for 05-09 Task 2 and the 05-01 sequences it runs. Do not start those tasks on the current re-read.

### 05-10

**Summary.** Fresh-process drill plus an in-process sweep is the right split, and the plan now says a crash is not a power loss. The sweep list includes the long `PutOldBack` from the safety archive.

**Strengths.**
- `RepoPaths.V2ProjectFiles` (`RepoPaths.cs:29-35`) picks up every `tests/**/*.csproj` outside `fixtures`. `tests/Directory.Build.props` already sets `TreatWarningsAsErrors` and `AnalysisLevel` `10.0-all`. A drill project under `tests/` satisfies `StrictnessTests` without a new expected-set row, as long as it does not bring its own props. Linking `TestEngine.cs` does not add a second `EngineServices.Create(` source file (`CompositionTests` searches that string).
- The dry-run role→index mapping is specified. Landing rows for "no live folder" include R1, RT, and RJ, which is what the call order actually produces.

**Concerns.**
- **LOW.** Four fault modes × every restore index × every recovery action × a copied world per choice is a long Release run. It is still the right test; it may need a longer timeout, not a smaller matrix.

**Suggestions.**
- If the Linux leg times out, raise the test timeout. Do not drop R8/R9/R10 or `KeepFolders` to make it fit.

**Risk.** LOW.

### 05-11

**Summary.** Empty allowance, docs, and the clause trace are the right exit. The legacy freeze holds on this tip.

**Strengths.**
- `git diff --stat 686da7f..HEAD -- legacy tests/SavegameBunker.Acceptance.V1 tests/SavegameBunker.Acceptance/Contracts .github` is empty. `7d28788` is not "the last commit before Phase 5 planning" (planning starts at `060cd81`), but nothing between `686da7f` and `7d28788` touches those trees either (only `CLAUDE.md`). The exit diff still sees every later execution commit.
- RST-08 stays pending. `legacy/` stays until Phase 9. Both match D-10.

**Concerns.**
- **LOW.** The anchor sentence should name `686da7f` or `060cd81^`, not `7d28788`, so the next reader does not "fix" the range and drop the early Phase 5 docs commits from view. The check itself is sound.

**Suggestions.**
- Correct the sentence. Do not retarget the diff in a way that ignores execution commits.

**Risk.** LOW.

### Cross-plan

Fix before execution, in this order:

1. **HIGH (05-09, sequences in 05-01).** Re-check aside coverage at `Execute`, not only at `Assess`, before any delete of O or T.
2. **MEDIUM (05-01).** `NotChecked` must not offer `FinishRestore` or silent `CleanLeftover`.
3. **MEDIUM (05-07).** The Task 3 command must fail while any Restore `_V2` result is still `pending:`.

Round-1 items checked and left standing: `KeepFolders`; lone parseable tmp as Valid; CRC-32 against the central directory; game id on the restored manifest and on the safety manifest; staging re-check at R3; `FolderObserver` instead of `Directory.Exists`; folder-move retry set separate from the shared `{0x20, 0x21}` set; empty-directory `Added` entries ignored by step 16a; Instant slack of 1h 1s.

Not re-argued: OD13, OD15, OD17, OD19, OD20, trash rename, no undo of a completed swap, `legacy/` until Phase 9, recovery UI in Phase 7.

### Orchestrator dispositions for round 2 (owner-confirmed 2026-12-12)

Verified against the sources before acting:

| Finding | Verdict | Disposition |
|---|---|---|
| HIGH 05-09: Execute re-reads presence and the safety stamp only, so a file added to the aside folder after Assess is deleted | Confirmed (`05-09-PLAN.md:33`, T-05-24) | Incorporate: recompute aside coverage immediately before any action that deletes O or T; an added or unreadable file returns StateChanged with no mutation |
| MEDIUM 05-07: Task 3 verify passes while Restore rows are still `pending:` | Confirmed (`scripts/skip-allowance.json` allows Restore; `check-test-skips.ps1:185-191` counts such skips as allowed) | Incorporate: the 05-07 verify uses a temporary allowance with `pendingAllowedSlices: []`; the committed file stays for 05-11 |
| MEDIUM 05-01: Verified + NotChecked offers FinishRestore at R5/R6 | Partly accepted (owner decision: middle way) | Only for S = Verified with C = NotChecked, R5/R6 drop FinishRestore (prompt [KeepFolders]), matching the in-process rule of 05-04 step 16a. For every non-Verified S, FinishRestore stays the user's explicit choice without the "safe" sentence. R3 unchanged. Update property 5 and the R5/R6 behavior rows |
| LOW 05-03: location of the Length + 1 cap | Accepted | Cap only in ExtractOneAsync; CopyAsync stays shared and unbounded (the packer uses it) |
| LOW 05-05: directory entry `sub/` plus `sub/file.dat` | Accepted | Add a Usable row; the clash rule stays "two file entries" |
| LOW 05-04: the single-slot queue is the only lock | Accepted | Name OperationQueue as the lock in the truth; no engine mutex |
| LOW 05-10: long Release run | Accepted | Raise the timeout if needed; never shrink the matrix |
| LOW 05-11: anchor sentence names 7d28788 | Accepted | Name 686da7f (last commit before Phase 5 planning); keep a range that sees every execution commit |

---

## Round 3 Review (owner-run, at 7df4399)

Verdict: **ready after one test pin**.

The three plans were reviewed from the round-3 prompt. Commit `7df4399` is not on `origin/dev/refactoring` (still `25feb33`), so every code citation is `path:line` at `25feb33`. Round-2 findings are not re-opened. The owner's middle way (R3 unchanged; only Verified+NotChecked drops `FinishRestore` in R5/R6) is consistent and is not argued again.

### 05-01

**Summary.** The table is still total over 13608 inputs. No input was added. Properties 5, 7, 9, 10 and 12 agree with the rows, including the middle way. The re-check is a step, not a new dimension.

**Concerns.**
- **LOW — "at most two renames" is not true of every sequence that deletes an aside folder.** R3 and R5 do a rename and then `DeleteTree`. R6 is only `DeleteTree`. A file created in a directory the walk has not visited yet is deleted. That is the same residual the engine already accepts after step 16a, and it is short. The sentence overstates how small the window is.

**Suggestions.**
- Say the residual is the delete walk after the re-check, not two renames. Do not change the rule.

**Risk.** LOW. Properties checked:

- 5: `FinishRestore` in R3 requires C ≠ NotCovered (Verified+NotChecked still offers it). In R5/R6 it additionally requires S ≠ Verified, so Verified+NotChecked and Verified+NotCovered do not offer it. Covered there is silent, not offered.
- 7: silent `CleanLeftover` still only R5/R6, Verified, Covered.
- 9: `PreviousSavesAreSafe` still needs Covered when an aside folder exists. NotChecked does not light it.
- 10: varying S and C still only moves the sentence, R5/R6 silence, `FinishRestore`, and safety-archive `PutOldBack`. `KeepFolders` stays.
- 12: R5/R6 read C only when S = Verified and exactly one aside folder is present, which is where C counts. Elsewhere C is normalized, so a non-Verified row cannot smuggle Covered.

NotCovered still beats a delete offer wherever the row consults C. Precedence between NotCovered and an unread sibling is an Assess rule; see 05-09.

### 05-09

**Summary.** The round-2 HIGH is closed for the case that was open: a file added, rewritten, or newly unreadable after Assess stops the action with `StateChanged` and no mutation, including the silent R5 path and the same-length same-time rewrite at R10 (part b). There is no Core livelock if the caller assesses again. One load-bearing rule is not in the behavior rows.

**Concerns.**
- **MEDIUM — NotCovered-over-unread is specified and not tested, and only R3 cares.** R5/R6 with S = Verified offer only `KeepFolders` for both NotCovered and NotChecked, so a wrong precedence there cannot delete. R3 still offers `FinishRestore` when C = NotChecked and withholds it when C = NotCovered. `Diff` does not compute that precedence (`Diff.cs:99` sets `Indeterminate` from `live.Unreadable.Count > 0` and does not return which paths). An Assess implementation that returns NotChecked on the first unread file never looks at a sibling that already differs from the manifest. The re-check then does not save it: part (a) is metadata against the listing, and part (b) runs only when the assessment showed Covered. `FinishRestore` deletes the differing file. None of the Task 2 rows is that pair (one file different, another unreadable).
- **LOW — `DiffResult.IsEqual` would livelock the case the plan just forbade.** Any unread path on the new walk makes `Indeterminate` (`Diff.cs:99`), including a path already on the listing. Stopping on `IsEqual` makes the R3 "no loop" row return `StateChanged` forever. The written rule (stop only on a new Added file, a Modified file, or an Unreadable path the listing does not hold) does not. The no-loop row guards it only if nobody "simplifies" the compare.

**Suggestions.**
- One R3 row: S = Verified, file A differs from the manifest, file B held unreadable. Assert C = NotCovered and choices without `FinishRestore`.
- In the re-check action, one line: do not use `IsEqual` or `Indeterminate` as the stop.

**Risk.** MEDIUM until that row is in the plan. The added-file, content-rewrite, and stable-unread cases in Task 2 do what round 2 asked. A caller that re-runs `Execute` on the same assessment after `StateChanged` spins; `KeepFolders` does not take the re-check, and a fresh Assess on R5 moves to `KeepFolders` only. That is not a Core livelock.

Answer to the attack: a file the verified archive does not hold can still be deleted (1) at R3 when C = NotChecked, including an unread file the listing already had, which is the owner's middle way, (2) at R5/R6 when S is not Verified, by explicit `FinishRestore`, (3) if it appears during the delete walk after a passed re-check. It cannot be deleted merely because it arrived during the prompt, which is what round 2 required.

### 05-07

**Summary.** The pending-skip hole is closed. Both verify commands point `check-test-skips.ps1` at a temporary allowance with `pendingAllowedSlices` empty. With an empty list the script's pending branch is a violation (`check-test-skips.ps1:185-191`). The committed allowance is untouched.

**Concerns.** None.

**Suggestions.** None. The Linux leg's own gate still uses `scripts/skip-allowance.json` (`test-linux-leg.ps1:96-99`), which allows Restore. The command's second `check-test-skips` re-reads that TRX with the empty allowance, so a pending row still fails the task. Platform skips are not pending and still pass.

**Risk.** LOW.

### Cross-plan

Before execution:

1. **MEDIUM (05-09, R3 in 05-01).** Pin NotCovered-over-unread with one R3 behavior row. Without it the only row where that precedence changes a delete is untested.
2. **LOW (05-09).** Say the re-check must not stop on `DiffResult.IsEqual`.
3. **LOW (05-01).** Replace "at most two renames" with "the delete walk after the re-check".

Nothing else. Do not reopen the middle way, the empty-allowance gate, or the round-2 HIGH.

### Orchestrator dispositions for round 3

Verified against the sources (`Diff.cs:99` sets Indeterminate from any unreadable path; `05-01-PLAN.md:211` says "at most two renames"; 05-09 Task 2 has no row pairing a differing file with an unreadable one):

| Finding | Verdict | Disposition |
|---|---|---|
| MEDIUM 05-09: NotCovered-over-unread precedence is specified, not tested; only R3 is affected | Confirmed | Add one R3 behavior row: S Verified, file A differs from the manifest, file B held unreadable; assert C = NotCovered and choices without FinishRestore |
| LOW 05-09: stopping the re-check on `DiffResult.IsEqual` / `Indeterminate` would livelock the no-loop row | Confirmed | One line in the Task 2 action: the stop rule is a new Added file, a Modified file, or an Unreadable path the listing does not hold; never IsEqual or Indeterminate |
| LOW 05-01: "at most two renames" overstates how small the window is | Confirmed | Name the residual as the delete walk after the re-check (a file created in a folder the delete has not reached yet); rule unchanged |

---

## Round 4 Finding (owner-supplied, at bb23990)

One question: a concrete sequence in which saves are lost. One finding: a writer changes `save.dat` after the
safety copy and before the move-aside, keeping its length and setting `LastWriteTimeUtc` back. Step 16a
compares metadata only (`05-04-PLAN.md:119`, `Diff.cs:35`, `Diff.cs:139-160`) and reads the folder as covered;
steps 18 and 19 then delete the only copy of those bytes. The plans named this as a known gap and tested no row
for it.

### Orchestrator disposition for round 4 (owner-confirmed 2026-12-12)

| Finding | Verdict | Disposition |
|---|---|---|
| MEDIUM 05-04: a late write that keeps length and time is deleted with the trash | Confirmed. The window opens at the step 9 probe, because EnsureBackup may already have read the file. Severity: unrecoverable, but the writer must keep both values | New step 17a: hash the old folder against the safety manifest after the move-in, before the trash rename; anything but Covered keeps the folder as a named leftover of `Restored`. No recovery-table change: a stop there is R5, which already decides by content. 05-01, 05-02, 05-04, 05-06, 05-09, 05-10, 05-11 updated; BHV-RESTORE-147 |

---

## Round 5 Findings (owner-supplied, at 18b69dd)

Three more ways in which bytes the safety archive lacks are deleted.

### Orchestrator dispositions for round 5 (owner-confirmed 2026-12-12)

| Finding | Verdict | Disposition |
|---|---|---|
| LOW 05-04/05-01: a write during or after the hash of step 17a is deleted; the text names only the time after the check | Confirmed | Wording: the residual runs from the hash of a file to its delete. No mechanism: the live path already holds the restored folder |
| MEDIUM 05-01/05-09: R3 with C = NotChecked still offers FinishRestore, which deletes an old folder with an unread file | Confirmed; it was the round-2 middle way | FinishRestore stays offered but keeps the old folder as a named leftover unless C = Covered |
| MEDIUM 05-01/05-09: R5/R6 without a Verified archive offer FinishRestore, which deletes what may be the last copy | Confirmed; it was the round-2 middle way | FinishRestore removed from R5 and R6: silent cleanup when Covered, else only KeepFolders |

One rule replaces the middle way: an aside folder is deleted only when Covered is proven, also after a click.
BHV-RESTORE-148. The metadata part of the aside re-check and its listing are dropped, because every delete now
needs the content proof.

---

## Round 6 Findings (owner-supplied, at cee52ad)

The deletion rule reads the same in the table, the properties and the behavior rows. Three inconsistencies remain.

### Orchestrator dispositions for round 6

| Finding | Verdict | Disposition |
|---|---|---|
| MEDIUM 05-01/05-09: PutOldBack at R10 deletes the trash before the extraction; if the archive is no longer readable then, the last local copy is gone | Confirmed. Round 1 rejected the other order, because it passes through R12 | Extract, verify, move in, then check and delete the trash. Staging beside trash, with live and old absent, is now R10, so a stop on the way can be finished |
| LOW 05-11: the CLAUDE.md and wiki wording, and its gate, state the delete without the condition | Confirmed | The order names the proof and its absence; a second gated phrase checks it in all three files |
| LOW ledgers: rows from rounds 1 and 2 ask for the opposite of the valid rows | Confirmed | Marked as superseded in place |

---

## Codex Review

Review did not run: codex exec failed with "The 'gpt-5.5' model is not supported when using Codex with a ChatGPT account" (probes with gpt-5.4, gpt-5.3-codex and gpt-5.2 failed the same way).

---

## Qwen Review

Review did not run: prompt exceeds the lane cap (86254 estimated tokens against 85196), and the Qwen OAuth free tier is discontinued on this host.

---

## Consensus Summary

One reviewer ran, so there is no consensus; its findings stand alone and are not down-weighted, because it cited `file:line` evidence throughout.

### Agreed Strengths
- (single reviewer) Swap order is safe against a process kill; architecture, ordering and test method are well above average.

### Agreed Concerns
Highest priority, from the reviewer's "Fix before execution" table:
1. Saves written after the safety copy are deleted with the old folder (05-01, 05-04, 05-09, 05-10). HIGH.
2. Manifest game identity (RST-03) is not checked anywhere (05-04 or 05-05, 05-09). HIGH.
3. Legacy verification compares a stream with itself (05-05). HIGH.
4. Extracted files are not flushed, yet R3 trusts them later (05-03, 05-09). HIGH.
5. Rows with no choice block further restores of that game (05-01, 05-04, 05-09). HIGH.
6. `Verified` does not prove the safety archive covers what is in `-old-` (05-01). HIGH.

### Divergent Views
None (single reviewer).
