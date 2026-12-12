---
phase: 5
reviewers: [claude]
reviewed_at: 2026-12-12T04:11:52Z
plans_reviewed: [05-01-PLAN.md, 05-02-PLAN.md, 05-03-PLAN.md, 05-04-PLAN.md, 05-05-PLAN.md, 05-06-PLAN.md, 05-07-PLAN.md, 05-08-PLAN.md, 05-09-PLAN.md, 05-10-PLAN.md, 05-11-PLAN.md]
models:
  claude: "unknown"
model_sources:
  claude: "unknown"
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

## Claude Review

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
