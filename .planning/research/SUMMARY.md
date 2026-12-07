# Project Research Summary

**Project:** SavegameBunker, milestone v2.0 Architecture rebuild
**Domain:** Windows desktop save-game backup/restore tool (WPF, .NET 10, ZIP archives, local-only)
**Researched:** 2026-12-08
**Confidence:** MEDIUM-HIGH

Inputs: STACK.md, FEATURES.md, ARCHITECTURE.md, PITFALLS.md in this directory, read against
`.planning/MILESTONE-CONTEXT.md`. Owner decisions OD1-OD17 and the phase structure 1-9 (§4) are locked.
This summary does not propose a new phase structure. "Implications for Roadmap" says which finding
changes or adds to which existing phase's scope or exit check, and separates (a) findings that fit
inside existing decisions, (b) items that need an owner decision, and (c) gaps in the plan.

## Executive Summary

v2.0 is a rebuild of a small, safety-critical desktop tool: back up game saves to ZIP, restore them with a
destructive directory swap, and keep every promise provable. The research confirms the plan's shape is
sound and buildable with **zero new shipped packages**. Everything v2.0 needs at runtime is in the .NET 10
BCL (`TimeProvider`, `System.Text.Json`, `System.IO.Compression`, `IncrementalHash`, `Mutex`, kernel32
P/Invoke). Build-only and test-only additions are small: `BannedApiAnalyzers` 5.6.0 (`PrivateAssets=all`),
`xunit.v3.mtp-off` 4.0.4, and `Microsoft.Extensions.TimeProvider.Testing` 10.11.1. The architecture that
makes the safety claims checkable is: a mutation-only `IFileOperations` seam with a call-index fault
injector that enters a "dead" state after a simulated crash, pure decision functions (`Diff`,
`RecoveryPolicy`, `BackupNeed`), data (not interfaces) for OS-resolved values, one `EngineServices.Create`
wiring function shared by App and `V2Driver`, and an `OperationQueue` that is a single-slot runner.

The recommended approach is to keep the owner's phase order and fold the research into it. Most
findings tighten scope inside phases 1-5 rather than add work. The three most expensive-if-missed items
are (1) the manifest must be built from the bytes actually packed, not from the directory walk (P-01);
(2) the API-ban list is incomplete as written in A3 and silently decays, so it needs a reflection-based
default-deny completeness test plus failing fixtures; (3) entry-name and path semantics must be validated
by one portable Windows-rules validator (not BCL `Path`) applied symmetrically at backup and restore
(P-02, P-03, P-15). Phase 2 is the load-bearing phase: cross-cutting shapes cannot be retrofitted.

The main risks are decision gaps rather than technical unknowns. Seven items need an owner decision
(section "Needs an owner decision") and ten plan gaps need a phase assignment (section "Gaps in the
plan"). Two research files disagree on specifics (mutex scope; acceptance-project split) and one plan
sentence is stale (ZIP async APIs now exist on .NET 10); all are resolved or routed below. A few
behaviours are documented but unmeasured (symlink fixtures, `subst`/SMB resolution, OneDrive placeholder
hashing, elevation ACL on the mutex), so Phase 3 and Phase 4 start with short Windows spikes.

## Key Findings

### Recommended Stack

The shipped stack (.NET 10 LTS, WPF, WPF-UI 4.3.0, CommunityToolkit.Mvvm 8.4.2) is unchanged and was
re-verified to build under `TreatWarningsAsErrors` + `AnalysisLevel=10.0-all`. The hard constraint
(exactly two shipped packages) holds. Findings marked "measured" were executed on Windows 11 and in the
Linux SDK container (SDK 10.0.404).

**Core technologies:**
- `TimeProvider` (BCL) plus `FakeTimeProvider` (test-only): every clock read, debounce, delay (B4). Measured: `Advance` fires timers and completes `Task.Delay` synchronously. `ZipArchive.CreateEntry` reads the wall clock itself, so the writer must always set `LastWriteTime` explicitly.
- `System.Text.Json`: manifest, journal, settings. Two option sets: `JsonSerializerOptions.Strict` (fail-closed) for machine-written files, lenient for hand-edited ones. Read the `version` field first with a lenient probe, then strict-parse the matching type, so a future manifest reports "unsupported version", not "malformed". Source-generated contexts for manifest and journal.
- `IncrementalHash` / `SHA256.HashDataAsync`: persisted SHA-256, hash while copying into the ZIP entry. 256 KiB buffer, `SequentialScan`.
- `kernel32!CreateFileW` + `GetFinalPathNameByHandleW` via `[DllImport]` in App behind a small Core interface: the only way to resolve links mid-path, case, 8.3 names and `subst` (measured; `ResolveLinkTarget` is blind to all four).
- `Microsoft.CodeAnalysis.BannedApiAnalyzers` 5.6.0 (build-only): RS0030 bans. Measured traps: entries without a parameter list match nothing; unresolved entries are silently ignored; files must be named `BannedSymbols*.txt`; .NET 10 added overloads the compiler prefers; argument values cannot be banned; per-file exemption works through `.editorconfig`, not the analyzer.
- `xunit.v3.mtp-off` 4.0.4 + `xunit.runner.visualstudio` 4.0.2 + `Microsoft.NET.Test.Sdk` 18.12.0: gives `Assert.Skip` and `SkipUnless` for the "pending" and OS-specific buckets, keeps `dotnet test <sln>` working, and coexists with the v1 xUnit 2.9.3 project until phase 2 deletes it. The default `xunit.v3` package breaks classic `dotnet test` on the .NET 10 SDK (measured).
- `AnalysisLevel 10.0-all` rather than `latest-all`: same rule set today, moves only when a person edits it (see owner decisions).
- Mutex (single instance), `.resx` with a checked-in **public** `Strings.Designer.cs` (an `internal` class crashes at XAML load; MSBuild-generated classes break the markup compile), `ContinuousIntegrationBuild` on CI only.

### Expected Features

Peer tools (Ludusavi, restic, Kopia, Duplicati, File History) set the bar. No peer persists per-file
content hashes in a player-openable archive and verifies them later, so a hash-backed "Check this backup"
is a genuine differentiator.

**Must have (table stakes):**
- "Nothing changed" is a calm, non-modal success, aggregated in bulk runs; "Back up anyway" in the row menu (OD8).
- Cancel on anything over about 1 s, with a "Cancelling..." state; cancel is a calm outcome; disabled with a reason during the restore swap; bulk cancel keeps finished games finished.
- Progress shows phase, bytes and smoothed throughput; ETA only after warm-up; producer-side throttle about 10 Hz.
- Restore confirmation names game, backup date, save folder, direction and the safety net; Cancel is the default; it must not claim a safety archive already exists (OD13) and must not name `-pre-restore` (OD15).
- Plain-language reason for every blocked row (overlap names both paths and offers one primary fix).
- Interrupted-restore prompt with safe actions only, deferrable ("Not now", "Open folder").
- Closed status vocabulary (Current, Changed, Partial baseline, Never, No saves, Unknown, Attention); summary is `backed up / games that have saves`; "verified" is reserved for hash checks.
- Single-instance second launch must do something visible (notice naming the catalog; raise the first window is the companion).

**Should have (competitive):**
- "Check this backup" (on-demand hash verification; no persisted "verified" badge).
- Restore result names the safety archive and how to undo.
- Restore preview from the same `Diff` (first to cut within v2.0 among the differentiators).
- Hash-aware migration copy on backup-root change (F4; already first in the cut order).

**Defer (v2.1+ or anti-features):**
- Persisted verified badge, scheduled integrity scans or repair, typed-name restore confirmation, blocking second-launch dialogs, early ETA, game-running detection, same-volume warning (owner-locked), tray icon and toasts, charts.

### Architecture Approach

Two projects (`Core` net10.0 with no Windows API; `App` WPF) plus Core.Tests, App.Tests, Acceptance and a
temporary Acceptance.V1. Dependency direction is one way and `EngineServices.Create(...)` is the single
wiring function used by `App.OnStartup`, `V2Driver` and Core integration tests. **Every method on
`IFileOperations` is a mutation; reads stay direct `System.IO`** so injection is complete without mocking
the filesystem (but see the read-side finding below). `FaultInjectingFileOperations` offers `FailBefore`,
`CrashAfter`, `Tear`, `CancelAfter`, and a post-crash dead state so the engine's own rollback cannot hide
a bug. Restore is four straight-line steps pinned by a `CallLog` order test; recovery is the pure
`RecoveryPolicy.Decide(plan, DiskState)` with a totality test over all 16 states times `LiveExistedBefore`.

**Major components:**
1. `IEngineDriver` (six slice interfaces: Paths, Catalog, Backup, Status, Scan, Restore) with `V1Driver` and `V2Driver`; `Pending.Skip` turns "not built" into a reasoned skip; reason prefixes `pending:` / `decision:` / `platform:` are machine-countable.
2. `IFileOperations` seam: `RealFileOperations` is the only file allowed to call banned symbols; the logger gets the unwrapped instance so log writes do not shift call indices.
3. `Snapshot` / `Diff` / `EnsureBackup`: walk (metadata, never opens files) then `Hasher.Fill` on candidates; manifest comes from the packing pass; result is a closed union with factory methods and an exhaustive `switch`.
4. `RestorePlan` + journal + `RecoveryPolicy` + `RecoveryRunner`: `new` is trusted only when `old` exists without `live`; recovery uses only the plan's absolute paths.
5. `OperationQueue` (single slot, background sweep pre-emptible, user ops rejected when busy) feeding `QueueBridge` / `CommandGate` / `RowListViewModel` in App; `IUiDispatcher` is `Post` only.
6. `KnownFolderValues` (data) and `IPathCanonicalizer` (interface; App implements via `GetFinalPathNameByHandle`, Core tests use a portable fake).

### Critical Pitfalls

1. **Manifest built from walk metadata (P-01)** — NTFS directory enumeration reports stale size and time for files a game still holds open, so a good archive fails its own verification. The packing pass produces `length`, `sha256` and `lastWrite`; `ArchiveWriter` returns the manifest, it never accepts one; record a "changed while reading" warning. Contract in phase 2, implementation in phase 4.
2. **Entry-name and path safety (P-02, P-03, P-15)** — `ExtractToDirectory` silently rewrites names, containment is best effort, device names (`NUL`, `CON`), colons (ADS), drive-relative names, trailing dots and duplicate entries all bypass a set-based membership check, and `Path.GetInvalidFileNameChars` is nearly empty on Linux. Use one portable `ArchiveEntryPath.TryParse` (split on `/`, reject the Windows set) and one comparer (NFC then OrdinalIgnoreCase), applied by the writer too, so "backup OK, restore refused" cannot happen. Own the extractor (`CreateNew`, tee hash, mtime from manifest); never call `ExtractToDirectory`. Note: Windows does not NFC-normalise; NFC folding is a deliberately conservative superset (fine for refusing overwrites).
3. **API-ban decay (P-13, STACK finding 1)** — The A3 list is incomplete from day one and silently leaks at every SDK bump. Prevention: generate IDs by reflection, assert every line resolves, assert default-deny completeness over `File`/`Directory`/`FileInfo`/`DirectoryInfo`/`ZipFile`/`FileStream`, assert exemptions equal one permitted file, add a `PinvokeImpl` reflection test, and one failing fixture per syntax category (overload, constructor, extension, method group, `using static`, property setter, type ban, pragma leak) with a compliant control build.
4. **Swap and link mechanics (P-04, P-05)** — `Directory.Move` has no cross-volume fallback; recursive delete cannot remove read-only files; the retry classifier keyed on one HResult either never retries or retries real permission errors; `Directory.Exists == false` is not "provably missing" (dangling links, offline drives). Resolve the save folder once with `GetFinalPathNameByHandle`, carry only a `ResolvedFolder` type into mutating steps, re-resolve before the move-aside, and record real HResults on `windows-latest` before fixing the classifier.
5. **Pending skips and driver drift (P-08, P-22)** — A skip is green in CI. Gate script parses TRX and fails on `pending:` skips beyond the phase's allowance and on any unknown reason prefix; keep the driver interface in user-visible outcomes only; one `NextBackupMoment()` instead of clock methods.
6. **Cancellation versus "never throw" (P-18) and late progress (P-17)** — one helper maps `OperationCanceledException` to `Cancelled`; cleanup uses `CancellationToken.None`; progress reports carry the operation id and are dropped by the queue when stale; Core tests use a synchronous `IProgress`.

## Implications for Roadmap

The phase structure 1-9 and the cut order in MILESTONE-CONTEXT §4 stand. The tables below say what each
phase gains. Nothing here reorders phases.

### (a) Findings that fit inside existing decisions

These change scope or exit checks of an existing phase, or refine wording. No owner decision needed.

| Phase | Added or changed scope | Source |
|-------|------------------------|--------|
| 1 | Settle xUnit choice in a spike before any port: `xunit.v3.mtp-off` for new projects, v2 project left alone until deleted in phase 2. Add `.gitattributes` (`*.zip binary`, `-text` for fixture directories) **before the first fixture is committed**. `InternalsVisibleTo` line is the only v1 edit and lands before the move. Driver review checklist: no internals, outcomes only, set-based assertions, `NextBackupMoment()`. Unit-test `V1MessageMap` with captured v1 outputs. Test-root helper with ACL reset, read-only clear, bounded delete, never outside root; `sbk-*` sweeper; capability probes (symlink, root, elevated, OneDrive) map to `platform:` skips. Pending-reason vocabulary fixed here. Names corpus (`CON`, `a.`, `a `, `C:x`, `..\x`, `a:b`, NFC/NFD pairs) as in-memory archives | STACK 9; ARCH 3, 10; P-08, P-16, P-22, M-03 |
| 1 (acceptance project shape) | Research files disagree: ARCH recommends two projects (`Acceptance` net10.0 plus `Acceptance.V1` net10.0-windows, so V2 is not double-counted on Windows); STACK measured one multi-targeted project (`net10.0;net10.0-windows`, `V1_DRIVER` constant). Both work. Take the two-project split: it keeps V2 counted once and makes phase 5 delete one project with no test edits. Record the multi-target shape as the fallback. Whitelist `Acceptance.V1` in the "no `legacy/` reference" architecture test | ARCH 3.1; STACK 9 |
| 2 | **Mutation inventory table** reviewed against phases 3-8 (adds `CopyNew` for F4, `AppendLine` for the log, `WriteDurable`, `ReplaceFile`, temp-file creation). **Read-side seam**: because writable-stream bans also catch shared-read opens, `IFileOperations` or a sibling read-only seam needs `OpenRead(path, share)` with `FileShare.ReadWrite or Delete` (v1's `File.OpenRead` uses `FileShare.Read` and fails against a game's open writer handle). Extend the ban list (full list in STACK 1 and ARCH 4.2): `FileInfo`/`DirectoryInfo` mutators, `Directory.CreateDirectory`, `File.Copy`, `File.SetAttributes`, symlink creators, `ZipFileExtensions`, `ZipArchive` write constructors, `Path.GetTempFileName`, `Registry`/`RegistryKey`, `Path.GetInvalidFileNameChars`/`GetInvalidPathChars`, `FileSystemWatcher`, and for B4: `DateTime.UtcNow/Today`, `DateTimeOffset.Now/UtcNow`, `Stopwatch.GetTimestamp/StartNew`, `Environment.TickCount`, `Task.Delay`/`WaitAsync`/`CancellationTokenSource(TimeSpan)` without `TimeProvider`, `Thread.Sleep`, plus the .NET 10 overload families (108 entries generated by reflection). Add the three guards (entries resolve; default-deny completeness; exemptions are an allowlist), a pragma-leak test, a `PinvokeImpl` test, and fixtures per syntax category with positive control. VM-boundary rule (no `System.Windows.Threading`/`Data` in view models) via namespace bans with `.editorconfig` globs for `Views/` and `Infrastructure/`; an IL-metadata test is the fallback | STACK 1, 12; ARCH 4.2; P-12, P-13, M-09 |
| 2 | Contract additions: `ArchiveEntryPath` validator and a single `WindowsPathComparer` next to `GameId`/`ArchiveName`; `ArchiveName` as a record `(LocalStamp, Kind, Sequence)` with its own comparer (never sort by string; `-1` sorts before `.zip`); `DosTime.Clamp` in exactly one place; cancellation helper (`Cancelled` is a first-class outcome); progress contract (synchronous `RecordingProgress<T>` in tests, operation id on every report, producer-side throttle); `ArchiveWriter` returns the manifest; `IFileOperations` documents transient error classes; `Failed(AllUnreadable)` as an `EnsureBackup` case; `ResolvedFolder` type for mutating restore steps; `OperationQueue` fully implemented (phase 7 may start right after phase 2); error enums each need a `.resx` entry, with a coverage test | ARCH 3-9; P-01, P-02, P-11, P-17, P-18, M-02 |
| 2 | Tooling: `10.0-all` suppression list per project (CA1515, CA2007, CA1822, CA5392, CA1838, CA1824 and test-project rules), CA1031 suppressed only inside the one exception-to-outcome helper; `legacy/Directory.Build.props` chained or standalone so strictness never reaches v1; nested-`dotnet build` fixtures outside the test project directory and outside the `.sln`; CI Linux job names projects (`Core.Tests`, `Acceptance -f net10.0`), not the solution. CLAUDE.md rewording: "two shipped packages", "test-only packages (xUnit, TimeProvider.Testing)", and the stale "no async overload, `Task.Run` is the honest wrapper" sentence (.NET 10 has `ZipArchive.CreateAsync`, `OpenAsync` and friends) | STACK 2, 3, 9 |
| 3 | Overlap resolution (F1) is tri-state `Overlap / Disjoint / Unknown(reason)`: catalog load never blocks on `Unknown`; a pre-action check refuses on `Unknown`. Runs off the UI thread with a per-path time limit and a per-volume `Unknown` cache (a dead SMB share otherwise freezes startup). Compare in NT form or after identical `\\?\` stripping, with segment-boundary logic (`D:\Backup` is not inside `D:\Backups`). Core owns the nearest-existing-ancestor walk (by error code, not `Directory.Exists`); App owns the P/Invoke. Fixtures: junction, `subst`, SMB loopback (`\\localhost\C$`), nonexistent subfolder, trailing separator, `..`. Step 0 is a Windows spike for `subst`, mapped drives and DFS | STACK 7; P-05, P-06 |
| 3 | Catalog write (F3): temp file in the same directory, replace with bounded retry, no non-atomic fallback when `File.Replace` is unsupported (exFAT, some SMB); resolve the catalog path once and write at the target; fixtures for symlinked, read-only and held-open catalogs; "changed externally" message covers BOM/line-ending changes | P-20 |
| 3 | Single instance (F5): static field, `createdNew` pattern, no `WaitOne`, no `ReleaseMutex`, `UnauthorizedAccessException` means "already running"; name injected so parallel tests do not collide; notice says the catalog argument was ignored and names the running catalog; GC test (`GC.Collect()` twice, start second guard). Raising the first window is the companion (FEATURES-G5) | STACK 11; P-14 |
| 4 | Manifest from packed bytes (P-01) with stale-walk verifier test; writer applies the same validator and comparer as restore (P-03); `ArchiveWriter` flow: `ZipArchive(fs, Create, leaveOpen: true)`, dispose archive, `Flush(true)`, dispose stream, then rename, pinned by a call-log order test (P-07); explicit UTF-8 without BOM, directory entries by trailing `/`, no `Update` mode, manifest entry cap (P-19); 65,536-entry ZIP64 fixture; .NET 10 does not check CRC-32, so the verifier must read each entry to the end and compare SHA-256, treating `InvalidDataException` as `Corrupt`; clamp entry times (1980-2107) but never the manifest value; manifest times stay `DateTimeOffset` at 100 ns; "newest" is manifest `createdUtc`, legacy uses the name stamp with ambiguous DST resolved to the earlier instant; open for read with share `ReadWrite or Delete` and bounded retry; status never opens a file and skips `.savegamebunker/` in a live folder (M-06); unrepresentable names (trailing dot or space) go to `skippedPaths` (M-01); hashing buffer 81920+ with `SequentialScan` | P-01, P-03, P-07, P-09, P-11, P-19, M-01, M-04-M-06 |
| 4 | Cloud and locked-file error classes: separate `Offline`/`ProviderUnavailable` from "locked" so the UI does not say "close the game" for an offline OneDrive. Raw attribute bits for `RECALL_ON_DATA_ACCESS` recorded in `Snapshot`; fake-attribute unit test for classification | P-10 |
| 4 | `Diff` logic and `WindowsPathComparer` tables first (pure, Linux), then walker and hasher, then store with legacy reader, then writer/verifier pair, then `EnsureBackup`, then `StatusEngine` + `BackupNeed` | ARCH 10 |
| 5 | Recovery state table in the plan before any code (already required) with `LiveExistedBefore` and "`new` is trusted only when `old` exists without `live`". Seed rows in ARCH 6.2. Add: recovery validates that staging and aside names contain the plan's operation id and sit beside the recorded save folder; the prompt re-reads disk state on button click and refuses if it changed (a launcher may recreate the live folder before the user answers, M-08); "safety archive not readable" distinguishes volume-not-found from corrupt and never disables "Put old saves back"; torn journal is written to a temp name, flushed, renamed (or length-checked) and classified "nothing started" | ARCH 6; P-07; M-07, M-08 |
| 5 | Swap mechanics: sibling staging and aside built from one resolved base string; `DeleteDirectory` clears read-only/hidden/system attributes bottom-up and never follows reparse points; post-swap cleanup failure is "succeeded with a leftover", never a failed restore; record HResults for (a) open `FileStream` inside the folder, (b) child process cwd inside, (c) ACL deny on parent, then key the retry classifier on the recorded codes (5 and 32/33 in the capped retry set); inject "live + old + new" through the fault wrapper, not the real filesystem (Linux renames over empty directories); cancel tested at every stage boundary; own extractor, no `ExtractToDirectory`; re-resolve link target immediately before move-aside; dangling link, volume-root target and link-in-ancestor fixtures | P-02, P-04, P-05, P-18 |
| 6 (UI-SPEC) | Decide the list control with P-21 in hand (DataGrid sort glyph desyncs when the view model replaces the collection; ContextMenu is a separate visual tree; right-click does not select; row state lives only on the row view model). Close the status vocabulary and copy (FEATURES table), including the word choice. Cover copy for: restore confirmation (verb-labelled, Cancel default), recovery prompt with "Not now"/"Open folder", close-while-running dialog, bulk outcome summary with one count per outcome kind, overlap explanation with one primary fix, migration copy offer with counts and free space, "Check this backup" results | FEATURES; P-21 |
| 7 | App tests beyond E4: stale sort glyph, in-place collection update (selection survives rescan), menu target versus selection, command enablement under the queue, late progress is a no-op, VM-boundary test green before any XAML. Migration copy offer must be idempotent, never overwrite a same-named different archive, offer nothing when the old root is gone or the new root already holds archives. `CommandGate` is the only command factory | ARCH 7; P-17, P-21; FEATURES |
| 8 | Keyboard shortcut tests (Ctrl+B / Ctrl+R target the selection, with a focused search box and a stale selection after filtering); menu popup scaling at 125-150 % | P-21 |
| 9 | Reproducibility claim wording: `ContinuousIntegrationBuild` on CI only plus `eol=lf` for `*.cs`, `*.xaml`, `*.resx`, `*.csproj`, `*.props` (CRLF vs LF checkouts change the DLL; Windows and Linux builds of the same tree still differ, so the claim is "rebuild on the same CI image", not "rebuild on your PC"). SPEC limits to state: ZIP entry times are DOS-time local and untrusted (manifest is truth); directory-entry durability not forced and exFAT/FAT32 lack a metadata journal; restore into a synced folder causes sync churn; per-directory case-sensitive folders unsupported; 260-character manual-restore limit | STACK 8; P-04, P-07 |

### (b) Needs an owner decision

Each item states what is open, the researchers' recommendation, and the phase it blocks.

| # | Decision | Options and recommendation | Blocks |
|---|----------|----------------------------|--------|
| B1 | **OneDrive dehydrated-file equality.** C2 demands definitive SHA-256 equality before any skip, so pressing Backup on an unchanged game with online-only files downloads every file, hashes it, then writes nothing (P-10). | (i) spec-strict: always hydrate, show "Reading from OneDrive" progress, honour cancel. (ii) "equal metadata plus dehydrated counts as equal" (what the cloud provider itself uses; cheaper, slightly weaker, cannot detect same-size same-time edits). Researchers do not pick; recommend (i) as default because the owner locked "definitive equality" for skipping, with (ii) available only as an explicit later setting. Record the outcome as a decision, not an accident | Phase 4 plan |
| B2 | **Silent versus prompted cleanup of `live + old` after a completed swap.** Failed post-swap cleanup leaves `live + old` forever; a prompt at every start causes prompt fatigue (P-04), a silent delete conflicts with "never a silent action on user data". | Recommend silent cleanup only when the safety archive is verified and the state is exactly `live + old` with matching ids; otherwise prompt. Needs owner sign-off because it relaxes the guardrail's wording | Phase 5 plan (state table) |
| B3 | **Restore writing a `-partial` archive before refusing.** Today OD13/C4 lets `EnsureBackup` write a `-partial` archive and then stop; each retry on a locked save adds another, possibly gigabytes, and restore "never deletes an archive" (P-09). | Recommend a readability probe before writing: restore stops before any write when a file is unreadable, naming the file. This changes C4's wording ("the partial archive stays") for the restore path only | Phase 5 plan; touches Phase 2 `EnsureBackup` contract (`AllowPartial` flag) |
| B4 | **`AnalysisLevel` `10.0-all` versus `latest-all`.** A3 says `latest-all`. `global.json` has `rollForward: latestFeature`, so a new SDK feature band can fail a build nobody touched (STACK 2). | Recommend `10.0-all` (one-token deviation, same rule set today). Not an OD conflict, but A3's text changes, so confirm | Phase 2 |
| B5 | **Pre-window `MessageBox` exemption.** A3 bans `MessageBox` everywhere, yet the second-instance notice and the last-resort crash report happen before any window or `DialogService` exists (STACK 11, ARCH gap 8). | Recommend one named exempt file (a tiny P/Invoke `MessageBoxW` class) listed in the exemptions allowlist test. Alternatives: a plain `Window`, or signal-and-exit with no dialog | Phase 2 (ban list) and Phase 3 (F5) |
| B6 | **`settings.json` comment policy.** F2 promises "change only its own entries, unknown entries survive". The `JsonNode` DOM drops comments on re-serialisation (STACK 4, P-20). | (i) document the file as comment-free and round-trip with `JsonObject`; (ii) patch text to keep comments. Recommend (i): smallest, and the seeded file need not contain comments. SPEC must say so | Phase 7 (decide before the writer) |
| B7 | **FEATURES-G1: equality memo persistence.** After a skip proves content equal but mtime differs (games rewrite identical saves on exit), the row and the startup reminder keep saying "changed" and re-nag on every launch. | (i) session-only memo keyed by (path, length, mtime) so row, summary and reminder agree; accept one re-check per launch. (ii) persist the hint in a machine-level file under `%LOCALAPPDATA%` (adds state beyond OD2's scope). Recommend (i) now; (ii) only if relaunch nagging proves real. Must be decided with C4 because shipping skip without it is a visible inconsistency | Phase 4 (status) and Phase 7 (row state) |

Smaller owner-adjacent choices (can be settled inside a phase plan, but flag them):
- **Mutex scope.** STACK recommends `Local\SavegameBunker.SingleInstance` (per logon session, per user). PITFALLS recommends `Global\SavegameBunker.<user SID>` because the same user in a second session (fast user switching, RDP) would otherwise get a second copy sharing `%LOCALAPPDATA%` journals and the catalog, defeating F5. The `Global\`+SID form matches OD14's intent ("a named per-user mutex") better and costs one line; recommend it, with the elevation case (`UnauthorizedAccessException`) handled as "already running". Settle in the phase 3 plan after the elevation spike.
- **Status wording.** "Protected" (plan text, "4 of 6 games protected") versus "backed up" (FEATURES: "protected" implies disk-failure resilience the app does not claim; the same-volume warning is deliberately absent). Recommend "backed up". Phase 6 decision.
- **Time tolerance for v2 manifests on exFAT/FAT32** (status hint only; skip decisions use `Content` level): decide in the phase 4 plan.
- **Cheap versus full verification of the safety archive at recovery**: recommend full (recovery is rare; say "safe" only when it passed). Phase 5 plan.

### (c) Gaps in the plan

Items the plan does not assign to a phase, with a recommended owner phase. Nothing re-opens an OD.

| # | Gap | Recommended placement |
|---|-----|-----------------------|
| C1 | **Known-games scan and `BulkRunRules.NeedsBackup`** are ported into the acceptance suite in phase 1, but phases 2-5 do not build them, while phase 5's exit requires zero pending. | Scan: phase 4 (reuses the walker; add the `Scan` slice flip to phase 4's exit). `BackupNeed` (counts a newest `-partial` as needing backup): phase 4 with status, as a pure function over `StatusResult` plus archive list |
| C2 | **`IPathCanonicalizer`** is missing from the phase-2 contract list but F1 requires a Windows API that cannot live in Core. Also reconcile the link-resolution mechanism: ARCH 6.3 says `ResolveLinkTarget`, STACK and PITFALLS show it fails for mid-path links, case, 8.3 and `subst`. | Phase 2: `IPathCanonicalizer.TryResolve(existingPath)` (App implements with `GetFinalPathNameByHandle`; Core tests and `V2Driver` use a portable implementation). Use the same resolver for F1, D5 and the catalog path. The Windows implementation runs the same abstract contract class in `App.Tests`; `subst` and 8.3 never run on Linux |
| C3 | **Mutation inventory** is incomplete in A3 (F4 copy, log append, setters, `FileStream` constructors, temp files) and "complete at phase 2 exit" is a RETROSPECTIVE lesson. | Phase 2 deliverable: one table reviewed in the phase-2 cross-AI review against phases 3-8, backed by the default-deny completeness test |
| C4 | **F4 relocation core** (`ArchiveRelocator`: copy plus verify) needs the store, verifier and `CopyNew`, but F4 is scheduled in phase 7, which would need phase 4 internals while "running against a fake". | Build `ArchiveRelocator` in phase 4; phase 7 builds only the UI and fake. Keep the cut order intact: the copy offer is still the first v2.0 item to move to v2.1 |
| C5 | **`SettingsStore` and `FileLog` logic** is Linux-testable only if placed in Core (A1's list omits them). The logger receives the unwrapped `RealFileOperations`. | Phase 7 plan: logic in Core, paths from App via `AppLocations` |
| C6 | **Single instance has no driver slice** and could fall between phases. | Phase 3, App-level class plus App.Tests; add to phase 3's exit check explicitly |
| C7 | **Acceptance.V1 references `legacy/`** while A2 says no v2 project may. | Phase 1/2: whitelist it as test-support in the architecture test and state so in the test |
| C8 | **`EnsureBackup` has no case for "nothing readable but something unreadable".** | `Failed(AllUnreadable)` rather than an empty `-partial`; confirm in the phase-2 contract review |
| C9 | **Cancel, close-while-running and recovery UX gaps** from FEATURES (G3 non-committal recovery choice, G4 close dialog, G6 bulk outcome summary, G8 result links, G9 "Show details" route to the log, G10 status vocabulary fixed before E5 finishes). | Phase 6 `UI-SPEC.md` content; phase 7 and 8 implementation. G8 and G9 are first to cut within these |
| C10 | **`V2Driver` is a second composition root** and could drift from `App.OnStartup`. | `EngineServices.Create(...)` is the one wiring function; both call it |

### Phase Ordering Rationale

- The owner's order holds up under research. Knowledge capture first is cheap and de-risks every later phase (xUnit choice, fixture hygiene, driver shape all must be decided before the first driver test).
- Phase 2 carries the heaviest load: ban list, mutation inventory, path validator, comparer, cancellation, progress, queue implementation, `IPathCanonicalizer`. Each is cheap now and expensive to retrofit (P-12, P-13, P-17, P-18). The cross-AI plan review should explicitly cover the mutation inventory and the ban-list completeness strategy.
- Phase 4 absorbs three items the plan left dangling (scan, `BackupNeed`, `ArchiveRelocator`), which keeps phase 5's "zero pending" exit achievable and keeps phase 7 independent of engine internals.
- Phase 5 is where the Windows-specific unknowns concentrate; its plan must contain the recovery state table plus the recorded-HResult fixtures before code. The `legacy/` deletion stays the last commit of the phase.
- Phases 6-8 inherit pitfall checklists (P-21, P-17) as test requirements, not as new scope.

### Research Flags

Phases likely needing `/gsd-plan-phase --research-phase <N>` or an explicit spike:
- **Phase 2:** plan review already scheduled. Add: ban-list generation and completeness (P-13), path validator and comparer (P-02, P-15), `TimeProvider` ban list (P-12), cancellation and progress contracts (P-17, P-18), `IPathCanonicalizer` shape, `10.0-all` suppression list against real code.
- **Phase 3:** spike first. `GetFinalPathNameByHandle` on junction, directory symlink (skips without privilege), `subst`, mapped drive, SMB loopback, unlettered volume, dead SMB share; mutex ACL under elevation and cross-session scope (P-06, P-14).
- **Phase 4:** research flagged. Manifest-from-bytes (P-01), symmetric name validation (P-03), OneDrive hashing cost (P-10, owner decision B1), archive naming and time (P-11), async ZIP APIs for entry-level cancellation (exist on .NET 10, not exercised), ZIP entry-name encoding (docs conflict; LOW-MEDIUM until tested), compression level (measure on a real save set).
- **Phase 5:** plan review already scheduled. Add: swap mechanics and retry classifier (P-04), link-target swap (P-05), partial-archive litter (owner decision B3), durability order (P-07), cleanup policy (owner decision B2).

Phases with standard patterns (skip research-phase):
- **Phase 1:** standard apart from the xUnit spike and fixture hygiene.
- **Phase 6:** standard; decide the list control with P-21 in hand and fix the status vocabulary.
- **Phase 7:** standard with P-17 and P-21 as the test checklist. Spike the DataGrid sort-glyph desync for an hour if DataGrid is kept.
- **Phase 8:** standard.
- **Phase 9:** standard; confirm the pending-skip gate is green and wired into CI, and word the reproducibility claim as above.

## Confidence Assessment

| Area | Confidence | Notes |
|------|------------|-------|
| Stack | HIGH | Versions read from the NuGet index on 2026-12-08; behaviour measured on Windows 11 and in the Linux SDK 10.0.404 container. MEDIUM for doc-only claims. Unmeasured: directory symlink fixtures (privilege), async ZIP API behaviour, Windows versus Linux build determinism cause |
| Features | MEDIUM | Peer behaviour from docs, changelogs and forum threads (Duplicati defaults disputed); UX copy conventions are general knowledge; GameSave Manager has no public restore-prompt docs, so nothing is claimed |
| Architecture | HIGH | Derived from the locked plan, v1 source and the test project; xUnit v3 dynamic skip is official. MEDIUM for BannedApiAnalyzers corner cases (resolved for most by STACK's measurements), the IL-metadata VM-boundary test, recovery table rows (seed only), and queue single-slot interpretation (confirm against UI-SPEC) |
| Pitfalls | MEDIUM-HIGH | HIGH where checked against Microsoft docs, dotnet/runtime source or v1 code (P-01, P-02 sanitisation, P-04 cross-volume and read-only delete, P-11, P-17, P-18). MEDIUM for AV and access-denied versus sharing-violation split; LOW-MEDIUM for `subst`/mapped-drive/DFS resolution, ZIP encoding docs conflict, invariant-mode normalisation |

**Overall confidence:** MEDIUM-HIGH

### Gaps to Address

- **Research files disagree on three details.** (1) Acceptance project split: take two projects (see (a), phase 1). (2) xUnit packages: ARCHITECTURE cites `xunit.v3` with runner 3.x; STACK measured that default `xunit.v3` breaks classic `dotnet test` on .NET 10 and that `xunit.v3.mtp-off` 4.0.4 with runner 4.0.2 works. STACK wins (executed, not read). (3) Mutex scope (see (b) smaller items).
- **ARCHITECTURE's claim that reads need no seam** is incomplete: shared-read opens collide with the writable-stream bans (STACK 1). Phase 2 must add the read-side open.
- **Plan sentence stale:** CLAUDE.md "`ZipFile.CreateFromDirectory` has no async overload so `Task.Run` is the honest wrapper" no longer holds on .NET 10. Fix in phase 2's CLAUDE.md edit; the walk is custom anyway.
- **C1 wording refinement:** "compared as Windows does (case-insensitive, after Unicode NFC normalization)" is a conservative superset of NTFS behaviour, not a copy of it. Say so in SPEC; it is correct for refusing overwrites.
- **Unmeasured Windows behaviour:** directory-symlink fixtures need Developer Mode or elevation (must skip with a reason, not fail); `subst`, mapped drives and DFS in `GetFinalPathNameByHandle` (docs guarantee only symlinks); retry classifier HResults; OneDrive placeholder hashing; elevation ACL on the mutex. Handle with the phase 3 and phase 5 spikes and record findings in the wiki.
- **Reproducibility is weaker than the plan implies** (LF/CRLF changes DLL bytes; Windows and Linux builds differ). Reword G1 in SPEC and README in phase 9.
- **Performance:** the 100-game, 1-second startup target depends on the status sweep never opening files and on off-thread overlap resolution with a per-volume `Unknown` cache; measure on the reference machine in phase 7.
- **Open design points for plans:** cheap versus full safety-archive verification at recovery (recommend full); whether the Windows leg of `Acceptance` references App for the real canonicalizer (decide in phase 3); `ArchiveVerifier` result for corrupt deflate streams is a normal outcome, not a crash.

## Sources

### Primary (HIGH confidence)
- NuGet flat-container index, read 2026-12-08: BannedApiAnalyzers 5.6.0, TimeProvider.Testing 10.11.1 / 11.0.1, xunit 2.9.3, xunit.v3 and `mtp-off` 4.0.4, runner 4.0.2, Test.Sdk 18.12.0.
- Executed experiments (Windows 11 and `mcr.microsoft.com/dotnet/sdk:10.0`, SDK 10.0.404): ban-list fixtures, `.editorconfig` exemptions, WPF scratch project under `10.0-all`, resx runtime check, ZIP/hash/mutex observations, junction/`subst`/8.3 comparison, deterministic builds, mixed v2/v3 solution, nested fixture builds (STACK.md).
- Microsoft Learn: ZIP/TAR best practices, `ZipArchiveEntry.LastWriteTime`, `GetFinalPathNameByHandleW`, File Times, placeholder guidance (PITFALLS.md).
- dotnet/runtime `FileSystem.Windows.cs`, `Directory.cs` (cross-volume check, read-only delete); xUnit v3 what's-new and migration docs (ARCHITECTURE.md, PITFALLS.md).
- `.planning/MILESTONE-CONTEXT.md` (locked decisions OD1-OD17, §2-§8); v1 source at `v1.0.2`.

### Secondary (MEDIUM confidence)
- Ludusavi changelog and docs, restic and Kopia verification docs, File History protection-status API, Akeeba exclusion docs, single-instance application guidance (FEATURES.md).
- Roslyn BannedApiAnalyzers help page (silent on accessors, attributes, method groups; behaviour re-verified by execution).
- Code analysis overview and MSBuild property docs (cross-checked by execution).

### Tertiary (LOW confidence, needs validation)
- Duplicati forum posts on verification defaults; Cygwin thread on stat-triggered OneDrive downloads; mutex DACL blog post (elevation case inferred); Microsoft Testing Platform migration summary (consistent with the reproduced error).
- Copy and interaction conventions (Windows copy dialog, git rebase, Word recovery): general knowledge, not freshly verified.

---
*Research completed: 2026-12-08*
*Ready for roadmap: yes*
