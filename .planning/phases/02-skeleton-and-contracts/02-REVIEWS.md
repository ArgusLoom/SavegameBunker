# Cross-AI Plan Review — Phase 2 contracts (scoped)

**Reviewer:** devlead (Hermes), 2026-12-10  
**Repo:** `~/projects/SavegameBunker` @ `a5b6991` (`dev/refactoring`)  
**Scope:** 02-05, 02-06, 02-07, 02-08, 02-11, 02-12 only. Bans/CI/`legacy/` out of scope.  
**Method:** plans vs v1 under `src/SavegameBunker` (tag `v1.0.2` still the citation target; working tree matches for the cited leaves). Pre-execution: no v2 Core/App yet.

**Verdict:** **ready after fixes.** No contract shape forces a phase-3–8 rewrite if the MEDIUM items below are applied before the owning wave runs. Inventory is complete enough to execute. Do not treat this as a ban-list review.

---

## 02-05

### Summary
Fixes CONT-04–07 once: `ErrorCode` + `ErrorParametersAttribute`, App-only `.resx` text via `Messages.Describe`, `Result<T>.Cancelled`, `Cancellable.RunAsync`, injected `TimeProvider`, `OperationProgress` + producer `ProgressThrottle`. Matches B2/B3/B4/D4 and v1 PathResolver’s four failure kinds.

### Strengths
- Arguments are format *values*, never the format string (T-02-16); coverage test pins `{0}..{n-1}` and forbids extra `Error_*` keys.
- `Cancellable` maps only the *caller’s* token onto a first-class `Cancelled` and runs cleanup with `CancellationToken.None` — CONT-06 / D4.
- Throttle uses `TimeProvider.GetTimestamp` / `GetElapsedTime` (Stopwatch banned in 02-03); tests use linked `RecordingProgress<T>` (`tests/SavegameBunker.Acceptance/World/RecordingProgress.cs`), not `Progress<T>`.
- Resx texts keep v1 meaning: empty (`PathResolver.cs:47`), unresolved variable (`:93`), not absolute (`:111`), unusable (`:117`) — Detail keeps exception text off the UI.

### Concerns

**MEDIUM — “final” progress inferred from `BytesDone == BytesTotal`.**  
`.planning/phases/02-skeleton-and-contracts/02-05-PLAN.md:196` forwards a report as final when the two longs are equal. A walk/hash phase that reports `0/0` (total unknown) or `n/n` mid-phase is always “final” and bypasses the throttle; a last report with `BytesDone < BytesTotal` is dropped. CONT-07 does not define this. Retrofit cost: every producer in 4–5.

**LOW — cleanup when the body never runs.**  
Behaviour list: cancelled-before-start never invokes the body (`02-05-PLAN.md:158`). Also: cleanup runs after the body in every case (`:169`). Unspecified whether cleanup runs if the body is skipped. A throwing cleanup can mask the body’s exception (`finally`).

**LOW — `Result<T>.Cancelled` plus domain-union `Cancelled`.**  
Documented in the plan’s assumptions; `EnsureBackupAsync` returns `EnsureBackupResult`, not `Result<T>`. No collision. Keep it that way.

### Suggestions
1. Add `bool IsFinal` (or `OperationPhase.Completed`) on `OperationProgress`; throttle on that flag, not on equal byte counts. Document `BytesTotal == 0` as “unknown”.
2. Spec: cleanup always runs (including skipped body); cleanup exceptions are observed after the body’s exception / do not replace `Cancelled`.
3. Keep `Messages.Describe` off `Detail`.

### Risk Assessment
Low if IsFinal is added now. Clock/cancel/string ownership will not need a retrofit. `MessagesTests` calling `EngineServices.Create(KnownFolderValues)` is valid until 02-12 replaces that overload (see 02-12).

---

## 02-06

### Summary
CONT-09: `IPathCanonicalizer.Canonicalize(string) -> string?`, fail-closed; portable impl for Core tests / `V2Driver`; App impl via `GetFinalPathNameByHandleW`; one abstract contract in `tests/Shared`. Matches ARCHITECTURE 8.2 and STACK finding 7.

### Strengths
- Null on every failure (relative, empty, unresolvable root, cycle, access denied) — overlap cannot treat a link as disjoint (T-02-18).
- Not-yet-existing paths: nearest existing ancestor + remaining segments. Needed for a backup root that does not exist yet (phase 3).
- Handle: desired access 0, full share, `OPEN_EXISTING`, `FILE_FLAG_BACKUP_SEMANTICS` (`02-06-PLAN.md:132`) — files and directories; query cannot mutate or lock the user’s handle.
- Portable walk is segment-by-segment + 40-hop cap (a single `ResolveLinkTarget` misses mid-path links; STACK finding 7).
- P/Invoke inventory scoped to `src/**/*.cs` (02-04); test-local `GetShortPathNameW` in App.Tests is outside that allowlist. Two new rows (`CreateFileW`, `GetFinalPathNameByHandleW`) are the right addition.

### Concerns

**LOW — portable impl on Linux given Windows-literal input.**  
`Path.IsPathFullyQualified(@"C:\x")` is false on Linux → null (fail-closed). Shared contract facts use host paths. Correct; do not “fix” it.

**LOW — App.Tests internals.**  
`WindowsPathCanonicalizer` is `internal sealed`. App.Tests needs `InternalsVisibleTo` (02-16 should already grant it; 02-06 does not say so).

### Suggestions
- XML-doc the portable limitations (`subst` / 8.3 / case) next to the Windows impl, as the plan already intends.
- Ancestor walk: canonicalize the existing ancestor *through the handle* (so a symlink parent + missing leaf is the target + leaf), then append. Do not append onto the unresolved parent string.

### Risk Assessment
Low. Shape is stable for phases 3–5. Synchronous interface is the right call (metadata only, already off UI thread).

---

## 02-07

### Summary
CONT-01–03 + ARCH-07: `GameId`, `ArchiveName` + comparer, `ArchiveEntryPath`, `WindowsPathComparer`; Paths slice live on `V2Driver`; `Paths` leaves `skip-allowance.json`. Rules match v1 `IdSlug` / `PathCompare` / `OwnArchiveName` with a few deliberate tightenings.

### Strengths
- `GameId` character rule is verbatim `IdSlug.IsSafe` (`src/SavegameBunker/Services/IdSlug.cs:31-44`) plus shared reserved-name helper. Escape-proof: no separator can appear, so `Path.Combine(root, id.Value)` is a direct child.
- A6 extras (`COM0`/`LPT0`/`CONIN$`/`CONOUT$`/superscripts): only `com0`/`lpt0` can hit `GameId` (other extras are outside `a-z0-9-`). No v1 test pins them (`BHV-IDS-006` is con..lpt9). Conservative and flagged.
- `PathCompare.IsSameOrInside` drive-root fix (`PathCompare.cs:28-48`) is copied; BHV-PATHS-027..029 (`PathsContract.cs:395-442`) pin it.
- Archive grammar covers every name v1 *writes* (Fixtures README table `tests/SavegameBunker.Acceptance/Fixtures/README.md:17-26`; `OwnArchiveName` at `BackupService.cs:1014-1016`).
- Claim “v1 `IsPartial` was case-sensitive” is true: `BackupArchive.cs:47-58` uses `Ordinal` / regex without `IgnoreCase`, while `OwnArchiveName` is `IgnoreCase`. v2 reading `-PARTIAL` as Partial is a behaviour change vs v1 status, and the plan already names it.
- ICU canary is the right tripwire for InvariantGlobalization (02-RESEARCH measurement).

### Concerns

**MEDIUM — `ArchiveName.TakenAt` vs v1 `ParseTakenAt`.**  
v1 parses **only** the bare `yyyy-MM-dd_HHmmss` form and falls back to file mtime for every suffixed name (`BackupService.cs:517-523`, comment `:270-271`). v2 always takes TakenAt from the 17 name characters (`02-07-PLAN.md` Task 2 behaviour). Listing order in a mixed folder can differ for `-partial` / `-1` / `-pre-restore` vs a bare name in the same second. Phase 4 “newest” / bulk restore (`GameActions.cs:153` filters `!IsSafetyBackup && !IsPartial`, then list order) can pick a different file than v1.

**MEDIUM — same-second collision order.**  
v1: `OrderByDescending(TakenAt).ThenByDescending(FilePath, OrdinalIgnoreCase)` (`BackupService.cs:459-460`) → `-9` sorts after `-10` as strings, so `-9` is “newer”. v2 numeric Sequence puts `-10` first (`02-07-PLAN.md:36,167`). v1 writes `-1`..`-100` (`BackupService.cs:37,274-276`), never `-0`/`-01`. Numeric order is the better “later write” rule, but it is not “reproducing v1”. Call it a fix in the XML doc.

**MEDIUM — `ArchiveEntryPath` must not call BCL path APIs.**  
On Linux `Path.GetInvalidFileNameChars()` is 2 chars and `Path.IsPathRooted(@"\x")` / `C:x` are wrong (02-RESEARCH). The behaviour list requires Windows rootedness and a hard-coded char table; the plan never forbids `Path.IsPathRooted`. An executor using the BCL will ship a validator that accepts `C:x` on Linux CI.

**LOW — `dir/` vs empty-segment rule.**  
`"dir/"` must pass as a directory entry; split on `/` yields a trailing empty segment. Special-case trailing separator *before* `ArchiveEntryEmptySegment`.

**LOW — Linux PathsContract_V2 in 02-07 verify.**  
`02-07-PLAN.md:133` runs the full `PathsContract_V2` filter on Linux. BHV-PATHS-027/028/029 are Windows-literal (`PathsContract.cs:396-419`) and have **no** skip today. **Not a blocker:** 02-15 Task 2 (wave 2, before 02-07 wave 8) adds `Capabilities.WindowsPaths()` skips on those tests (`02-15-PLAN.md:139-149`). 02-07 must not strip them.

**LOW — null handling “like StringComparer”.**  
`Equals(null,null)` is true; `GetHashCode(null)` throws. Say which.

**LOW — Task 3 `read_first`.**  
Fixtures README is only the v1 names table (26 lines). Hostile corpus is `Fixtures/archives/crafted/` (KNOW-07), not that README.

### Suggestions
1. Document TakenAt-from-name (no mtime fallback) and numeric `-10` > `-9` as intentional v2 rules; pin them with tests against the fixture table plus a `-9`/`-10` pair.
2. One sentence in Task 3: hard-code Windows invalid chars and rooted/drive-relative/UNC checks; never `Path.GetInvalidFileNameChars` / `Path.IsPathRooted`.
3. Trailing-separator handling before empty-segment.

### Risk Assessment
Medium until TakenAt and comparer deltas are explicit. `GameId` / entry validator shapes are sound. A6 is an owner glance, not a blocker.

---

## 02-08

### Summary
CONT-08: 12 mutating members + uncounted `OpenSharedReadAsync`, `PhysicalFileOperations`, call-index fault wrapper with dead state, harness, mutation inventory vs phases 3–8. This is the expensive contract.

### Strengths
- Member list matches ARCHITECTURE 4.1 plus the two corrections (WriteNew, OpenSharedRead). Catalog seed = `WriteNew` (fail if exists) matches `GameCatalog.cs:88`. Catalog save = `WriteDurable` then `File.Replace` with `File.Move` fallback when the target vanished (`GameCatalog.cs:208-225`) — inventory row names that.
- Restore order in v1 (`RestoreService.cs:107` safety backup, `:141-144` sibling extract, `:180` aside, `:199` move in, `:208` move-old-back) maps onto CreateDirectory / CreateArchive / PublishNew / ExtractArchive / MoveDirectory / DeleteDirectory / WriteDurable. CallLog can be the restore-order oracle.
- Dead state after CrashAfter/Tear, including later `OpenSharedRead` (`02-08-PLAN.md:34,120`): rollback cannot touch disk. Logger uses the unwrapped instance (ARCHITECTURE 4.4) so log appends do not shift indices.
- DeleteDirectory: reparse points deleted as links, not followed (`02-08-PLAN.md` Task 2) — do **not** call `Directory.Delete(path, recursive: true)` (Windows follows junctions). T-02-26.
- ExtractArchive: planned entries only, refuse `.savegamebunker/`, refuse comparer-duplicates, `IsSameOrInside` before write, `CreateNew` (T-02-27).
- CreateArchive: ZIP times from payload, clamped 1980–2107, hashed while packing, manifest via `BuildManifest` (BAK-02 / Open Question E). One counted call is enough: a crash inside leaves stale staging; Tear covers a torn zip; phase 4 deletes stale staging.
- Harness stop criterion (`Triggered == false` ⇒ return n−1) still reports the true call count when the last-call crash is swallowed by the operation’s catch (Triggered stays true until n+1).
- `scripts/test-linux-leg.ps1` is created in 02-01, so 02-08 verify references resolve.
- v1 has **no** `0x80070020` literal; starting TransientLockHResults `{0x80070020, 0x80070021}` plus RST-12 adjustment is honest.

### Concerns

**MEDIUM — Tear on `PublishNew` is not a crash oracle.**  
`02-08-PLAN.md:185` truncates the *published* target. `File.Move` without overwrite is atomic: a kill during publish leaves the source, not a half file at `to`. Treat Tear as pessimistic stress; CrashAfter is the kill oracle. One sentence in the inventory / wrapper XML doc.

**LOW — catalog parent `CreateDirectory`.**  
Inventory gives phase 3 no `CreateDirectory` for the catalog file’s parent (`02-08-PLAN.md:250`). v1 writes into an existing directory. If phase 3 ever seeds under a missing folder, `WriteNew` throws `DirectoryNotFoundException`. Local-data `CreateDirectory` is scoped to phases 5/7 (`:258`). Record “catalog parent is assumed to exist” or add a row.

**LOW — ExtractArchive ordinal lookup vs `WindowsPathComparer`.**  
Duplicates refused with NFC/case folding; lookup is exact ordinal (`02-08-PLAN.md` Task 2). v2 round-trip is consistent. A crafted NFC/NFD zip fails closed (`InvalidDataException`). Acceptable; phase 5 manifest membership is the real guard.

**LOW — ZIP LastWriteTime tests vs UTC CI.**  
STACK finding 5: local DOS digits, ubuntu-latest is UTC. Assert via manifest / clamped local conversion, not Explorer wall-clock on the agent.

**LOW — OpenSharedRead vs ARCHITECTURE 4.1.**  
ARCHITECTURE keeps reads off the seam; CONT-08 puts shared-read on it because `File.Open*` bans catch it. Plan’s Open Question D is the right resolution. `ZipFile.OpenRead` stays off-seam (ARCHITECTURE 4.2); verifier does not need a second read member.

### Suggestions
1. Annotate Tear(PublishNew) as non-crash-faithful.
2. Inventory footnote: catalog parent exists; else add `CreateDirectory`.
3. Do not add a counted index inside CreateArchive for the manifest entry.

### Risk Assessment
Low–medium. Seam is complete for 3–8 if catalog-parent is decided. Changing a member later shifts every crash index — this is the one plan that must not churn after execution.

---

## 02-11

### Summary
CONT-10: `EnsureBackupResult` closed union + `Match` + `RestoreGate`, `Snapshot`/`Diff` contracts, backup/restore facades, factory-only `GameOutcome`. OD13/OD20/C4 encoded as types.

### Strengths
- Gate truth table (`02-11-PLAN.md:33,227`) matches C4: continue only Created / Reused / NothingToProtect; stop on Partial / Failed (incl. `AllUnreadable`) / Cancelled.
- `EnsureBackupOptions.ForRestoreSafetyCopy` (`AllowPartial: false`) is the correct OD20 mapping (A8). Failed(`SaveFilesUnreadable`) names the file; no partial safety archive.
- `Match` instead of “exhaustive switch” is the right C# correction of ARCHITECTURE 5.2.
- `IsProvablyEmpty` never true when anything is unreadable — matches ARCHITECTURE 5.1; factory rejects Missing+unreadable.
- `IRestoreEngine` has no Delete member (OD13); `OutcomeFactoryTests` name-contains-`Delete` guard is slightly brittle but aimed the right way.
- `Diff.Compare` throws until BAK-09; no test calls it — `TreatWarningsAsErrors` unaffected.
- Additive facade growth (`ICatalogService`, extra `IBackupEngine` members) is realistic; adding a **union case** later is *supposed* to break every `Match`.

### Concerns

**MEDIUM — restore confirm is not the queue’s `AwaitConfirmationAsync`.**  
`IRestoreEngine.RestoreAsync(..., Func<RestorePrompt, CancellationToken, ValueTask<bool>> confirm, ...)` (`02-11-PLAN.md:170`) does not take `OperationContext`. 02-12 puts AwaitingConfirmation only on `OperationContext.AwaitConfirmationAsync` (`02-12-PLAN.md:136,148`). Single-game OD13 “ask first” can sit in `QueuePhase.Running` unless phase 5/7 wraps `confirm` through the context. Two confirmation paths is a phase-7 retrofit of UI state (E1: queue is the one source).

**LOW — `RestorePlan` not in this plan.**  
Research Pattern 8 / CONT-10 prose mention a `RestorePlan` record (ids, staging/aside names, safety archive). 02-11 ships `RestoreRequest`/`RestorePrompt` only; journal types wait for phase 5. Additive, but say so — do not let phase 5 invent a second restore-request shape.

**LOW — `nothing to protect` continues restore.**  
Empty/missing save folder → swap still runs. Correct, as long as unreadable is never empty (factory + `IsProvablyEmpty`). Tests already cover that.

### Suggestions
1. XML-doc on `RestoreAsync`: the queue body must call `context.AwaitConfirmationAsync` (or pass a confirm that does). One sentence in 02-11 Review items and 02-12.
2. Explicitly defer `RestorePlan` to phase 5.

### Risk Assessment
Low for backup/snapshot shapes. Medium for restore UX state unless confirm is wired through the queue now (docs only — no extra types).

---

## 02-12

### Summary
CONT-11: single-slot `OperationQueue` fully implemented; `EngineServices.Create` frozen at five parameters; App / `V2Driver` / Core tests share it. Observer outbox is the important correction of ARCHITECTURE 7.1.

### Strengths
- Busy rejection, no FIFO; sweep pre-empted cooperatively and re-run; two fields not a list (`02-12-PLAN.md:148,228`).
- Observer never called under the lock; re-entry and deadlock tests are named (`:142`, `Observer_is_called_without_the_queue_lock_held`). Outbox + single deliverer + `finally` clear is a coherent algorithm (no lost-wakeup if the empty-check and mark-clear are under the same lock).
- `AttachObserver` once, before first start — Create keeps five parameters.
- `OperationFaulted` so a body exception does not vanish on the pool thread.
- Create signature matches ARCHITECTURE 9; `AppLocations` belongs here (8.1).
- InternalsVisibleTo Core.Tests (02-01 A7) makes `EngineServicesTests` using internal `FileOperations` legal.

### Concerns

**MEDIUM — `Create` overload replacement vs 02-05 tests.**  
02-12 “replaces the old overload” (`02-12-PLAN.md` Task 1). 02-05 `MessagesTests` uses `EngineServices.Create(<test KnownFolderValues>).Paths.Resolve(...)` (`02-05-PLAN.md` Task 1). That file is not in 02-12 `files_modified`. Solution build in 02-12 will fail until every call site is updated. CompositionTests then claims Create appears only in AppComposition, V2Driver, Core.Tests — App.Tests must not keep a private factory.

**LOW — Busy sweep is dropped.**  
A `StatusSweep` TryStart while a user op runs returns Busy and is not remembered (only a *pre-empted* sweep is). Phase 7 must re-issue on a timer. Document next to E1.

**LOW — TryStart may return before the observer sees Running.**  
Stated in Review items (`02-12-PLAN.md:230`). UI must read `Current` / wait for Version, not assume TryStart-Started means the observer already ran.

### Suggestions
1. Expand 02-12 Task 1 to grep `EngineServices.Create(` under `src/` and `tests/` (exclude fixtures) and update every hit; add `MessagesTests` to `files_modified` or give it the five-arg form in 02-05 already (test helper).
2. One line: App timer re-issues StatusSweep after Busy.

### Risk Assessment
Low for queue semantics if the two observer tests stay. Medium only for the Create call-site sweep. Do not put the observer callback back inside the lock.

---

## Cross-plan

### Dependency order (scoped)
`02-05` (codes, cancel, clock, progress) → `02-07` (more codes + Paths live) → `02-08` (`ArchiveEntryPath` on payload). `02-06` ∥ `02-05`. `02-11` needs 02-05/02-07 types, not the seam. `02-12` needs 02-06 + 02-08 + 02-11. Matches the wave map. 02-15 (windows-paths skips) is *before* 02-07; required for 02-07’s Linux Paths filter.

### Mutation inventory (02-08 table vs 3–8)
Present: catalog seed/write, backup staging/publish/cleanup, safety copy (reuse backup rows), journals, extract, aside/in, aside delete, recovery moves/deletes, settings write, log append (unwrapped), relocation `CopyNew`, picker `DeleteFile`, shared-read.  
Not missing as mutations: settings delete (none), live-folder `MoveFile` (covered by `MoveDirectory`), archive listing reads (off-seam).  
Open: catalog parent `CreateDirectory` (assume exists).  
Do not split `CreateArchive` into per-entry indices.

### What would force a retrofit if left wrong
1. Progress “final” = equal byte counts (02-05).  
2. `ArchiveName.TakenAt` / comparer silently disagreeing with v1 “newest” (02-07) without a documented rule.  
3. Adding a seam member after 02-08 execution (index shift).  
4. Restore confirm bypassing `AwaitConfirmationAsync` (02-11/02-12) — UI state fork.  
5. `Directory.Delete(recursive)` in `DeleteDirectory` — junction deletion of user data.

### Open questions for the owner (cheap)
- A6: keep `com0`/`lpt0` rejected on `GameId`? (Recommended: yes.)  
- TakenAt-from-name vs v1 mtime fallback for suffixed archives: accept as v2? (Recommended: yes, document.)  
- Numeric `-10` after `-9`: accept as v2? (Recommended: yes, document.)

### Strongest parts (do not “improve” away)
- Fail-closed canonicalizer; factory-only outcomes + `RestoreGate` via `Match`; fault dead state; observer outbox; `OpenSharedRead` share mode; DeleteDirectory as link-safe walk; GameId character set identical to v1.

---

## Disposition (worked in 2026-12-10, before execution)

Every MEDIUM and LOW finding was applied to its plan as a surgical edit; each plan names it as
"Review 02-NN (2026-12-10)" under Review items or Assumptions.

| Finding | Plan | Disposition |
|---|---|---|
| Final progress inferred from equal byte counts (MEDIUM) | 02-05 | `OperationProgress.IsFinal`; `BytesTotal == 0` means unknown; throttle never infers finality |
| Cleanup when the body is skipped; cleanup masking the body (LOW) | 02-05 | cleanup runs once in every case; its exception never replaces the body's exception or Cancelled |
| Ancestor walk appends onto unresolved parent (suggestion) | 02-06 | ancestor canonicalised through its handle, then segments appended; contract fact for symlink + missing leaf |
| App.Tests internals (LOW) | 02-06 | `InternalsVisibleTo` from plan 02-16 confirmed; step 0 adds it if missing |
| TakenAt from name vs v1 mtime fallback (MEDIUM) | 02-07 | accepted as a v2 rule, documented and pinned by a test |
| Numeric `-10` after `-9` (MEDIUM) | 02-07 | accepted as a v2 rule, documented and pinned by a `-9`/`-10` test |
| `ArchiveEntryPath` must not use BCL path APIs (MEDIUM) | 02-07 | hard-coded Windows rules; `Path.GetInvalid*Chars`/`IsPathRooted`/`IsPathFullyQualified` forbidden; Linux cases added |
| `dir/` vs empty segment; comparer null semantics; read_first (LOW) | 02-07 | trailing separator removed before the empty-segment rule; null semantics spelled out; crafted corpus path added |
| Tear on PublishNew is not a kill oracle (MEDIUM) | 02-08 | XML doc on `FaultPlan.Tear`; inventory note |
| Catalog parent `CreateDirectory` (LOW) | 02-08 | parent assumed to exist (as v1); recorded in the inventory row |
| ZIP times on UTC CI; NFC/NFD lookup; no per-entry indices (LOW) | 02-08 | inventory notes |
| Restore confirm bypasses `AwaitConfirmationAsync` (MEDIUM) | 02-11, 02-12 | XML doc on `IRestoreEngine`/`RestoreAsync`: the queue body routes `confirm` through the context |
| `RestorePlan` missing (LOW) | 02-11 | deferred to phase 5 as an extension of `RestoreRequest` |
| `Create` overload replacement breaks 02-05 `MessagesTests` (MEDIUM) | 02-12 | call-site sweep step; `MessagesTests` added to files_modified and moved to `AppComposition.CreateEngine()` |
| Busy sweep dropped; TryStart before observer (LOW) | 02-12 | documented |

Owner questions, decided by the recommended default under the autonomous-run rule (reversible
before phase 3/4 code depends on them; listed for the owner's sign-off):
- A6: `com0`/`lpt0` stay rejected on `GameId` — yes.
- TakenAt from the name for suffixed archives — accepted as v2.
- Numeric `-10` after `-9` — accepted as v2.

### Self-review (orchestrator, after the edits)

- Consumers of the changed shapes checked: no other plan constructs `OperationProgress`; the only
  `EngineServices.Create(` callers outside 02-12's list were 02-05 `MessagesTests` (now swept) and
  Core.Tests (allowed by `CompositionTests`).
- `AppComposition.CreateEngine()` is side-effect free (02-12 `AppCompositionTests` already calls it),
  so `MessagesTests` may use it.
- No acceptance-criteria grep count in the edited plans changes because of the edits.
- No new HIGH finding.
