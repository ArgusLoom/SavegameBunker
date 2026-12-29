---
gsd_state_version: "1.0"
milestone: v2.0
milestone_name: Architecture rebuild
current_phase: 09
current_phase_name: Cutover
status: executing
stopped_at: Completed 09-12-PLAN.md
last_updated: "2026-12-29T00:26:27.680Z"
last_activity: 2026-12-28
last_activity_desc: Phase 09 execution started
state_head: 3d2426fc52398b99132c5efd7e3a752bbbee20a8
progress:
  total_phases: 9
  completed_phases: 8
  total_plans: 110
  completed_plans: 107
  percent: 98
---

# Project State

## Project Reference

See: `.planning/PROJECT.md` (updated 2026-12-16)

**Core value:** A user can put a game's save data somewhere safe and get it back again, from one window, and can see at a glance whether either action is worth doing right now.
**Current focus:** Phase 09 — Cutover

## Current Position

Phase: 09 (Cutover) — EXECUTING
Plan: 13 of 15
Status: In progress
Last activity: 2026-12-28 — Phase 09 execution started
(`70f6273`, `11887e8`: a busy folder switch is said, closing does not wait for the re-run check, timed-out
settings no longer overwrite the file); wiki and SPEC (`a901839`); `.planning/codebase/` rewritten for v2.
Before that: `ShellViewModel` split into `ShellStartup` and `ShellActions` (`e765d94`, `3947fc1`).

Progress: [█████████░] 98% of phases
V2 acceptance: 354 of 357 `_V2` results pass (99 %), the milestone's progress metric (ROADMAP "Progress metric"); Phase 5 exit, measured on the Windows dev host on 2026-12-16, the other 3 are platform skips, none pending (315 of 357 on the Linux leg, all other results platform skips)
Also planned: Phase 08 (Remaining UI) — 18 plans

## Decisions Made

Full decision history consolidated into `.planning/PROJECT.md`'s Key Decisions table. v2.0's owner
decisions OD1–OD25 live in `.planning/MILESTONE-CONTEXT.md` §6.

v1.0.1 entries (archived with the milestone):
- [Phase 01]: Baseline suite total (629) derived arithmetically from the first full-suite run (630) minus this plan's own first added fact, matching ROADMAP.md's quoted figure exactly
- [Phase 01]: Branch refactor/v1.1-phase-1 created from main at the baseline commit; all phase commits land there, main is never pushed directly
- [Phase 01]: REF-04's rename cap is pinned at the code's real boundary — the ladder tries the bare name plus -1…-100, so 101 occupied names fail and 100 still succeed as -100.zip; only the failure message changed
- [Phase 01]: StatusSweepCoordinator extracted; REF-04b surfaced per-row on the Game cell (D-P04-01)
- [Phase 01]: REF-02's ~700-line ceiling accepted as measured (1,556 total / 761 code-only) — owner decision, no further split

v2.0 Phase 1 (Knowledge capture) entries; the main ones are also in PROJECT.md Key Decisions:
- [Phase 01]: Plan 01-01: .gitattributes/.gitignore lines appended LF so CRLF-sensitive grep criteria match; git normalises on commit
- [Phase 01]: Plan 01-01: inventory-v1-tests.ps1 -Format Markdown requires -TrxFile (rows carry recorded results)
- [Phase 01]: Plan 01-22: skip gate <f> failed counts findings (failed results, bad skip reasons, zero-result case); a nonexistent lint -TestsPath skips the trait checks
- [Phase 01]: Plan 01-02: ContractCompletenessTests keeps its rule in a pure FindProblems function tested with internal sample types, and requires the single subclass to be named <Contract>_V1
- [Phase 01]: Plan 01-02: V1MessageMap wraps patterns as anchored invariant-culture regexes with no IgnoreCase; zero or several matching rules throw UnmappedV1MessageException
- [Phase 01]: Plan 01-03: probes run the real operation in a scratch folder and the deny-acl and junction probes call the generators themselves; path-taking generators refuse anything outside <temp>/sbk-*
- [Phase 01]: 01-04: lint-wiki does not pin the log.md op set (heading shape and date only); pending class sections warn once per class; citations checked via one git ls-tree of v1.0.2
- [Phase 01]: check-test-skips: a decision: skip is legal only on a class ending _V1; an unresolvable class counts as other
- [Phase 01]: 01-06: wiki log op set gains 'create' (documented in about.md); body citations of v1 code use full repository paths
- [Phase 01]: 01-07: fixture corpus generated once against v1.0.2 code; catalogs UTF-8 no BOM, LF; ancestor check is a verify-time git command, not a unit test
- [Phase 01]: 01-23: diagnostics step uses if !cancelled() so runner capabilities print even when tests fail; skip gate keeps success()
- [Phase 01]: 01-08: index.md gets a top level section for about.md; failed-resolution tests assert PathFailureKind and assert Subject only where v1 asserted message content; PathCompare.Normalize observed through ToTemplate, IPathsDriver unchanged
- [Phase 01]: BackupOutcome gets an optional Subject (the folder or game a failure names) so ported failure assertions keep their strength without reading prose
- [Phase 01]: Archive kind is asserted through NameKind, not the -partial file-name suffix, because v2 may carry the kind in a manifest (OD12)
- [Phase 01]: The two OD1 failure texts (save folder is also the backup folder) have no BackupRules row; WriteFailed excludes them so plan 01-13 adds rows without ambiguity
- [Phase 01]: 01-11: IScanDriver records unchanged; display-name order tests (BHV-SCAN-003, 012) use ids that sort opposite to display names
- [Phase 01]: 01-12: UI prose blocks record v1 code where it differs from SPEC (Restore stays enabled with an unset backup folder) and record that v1 shows no message after the PCGamingWiki button
- [Phase 01]: 01-12: BHV-UI IDs run 001-036 main window, 037-057 dialogs; plan 01-16 appends from 058
- [Phase 01]: 01-15: Compare returns ComparisonResult (verdict, newest archive time, elapsed) because the ported assertions read NewestTakenAt and Elapsed; StatusOutcome carries LastModified
- [Phase 01]: 01-15: oversized limits, bulk target selections and bulk closing outcomes are pure IStatusDriver members; the bulk outcome shape is read by matching v1 prose through V1MessageMap and fails on unknown text
- [Phase 01]: 01-15: SaveStatus.Error text is not carried through the driver; the PathError kind is the contract
- [Phase 01]: 01-09: ICatalogDriver gains DefaultCatalogPath, FatalMessage, Message, MissingId and NullEntry so ported catalog assertions are not weakened; CatalogProblem.Subject is the label the message leads with
- [Phase 01]: 01-09: Shipped_games_json test listed as impl-detail; the Unreadable fatal kind is pinned with an exclusive FileHold (BHV-CATALOG-036)
- [Phase 01]: 01-13: OD1 overlap tests assert the refusal only (Failed, LayoutOverlap, no archive, byte-identical files); status/size of an overlapping game is not asserted, wording belongs to APP-07
- [Phase 01]: 01-13: V1Driver maps no pruned-subfolders or oversized-archive warning; every test that would meet them is skipped on V1 or lives in RestoreServiceTests
- [Phase 01]: 01-14: archive limits asserted end to end through crafted zips; RestoreOutcome gains Subject/Detail; OD17 restore tests (junction, unreadable subfolder) skip on V1
- [Phase 01]: Plan 01-16: engine-pinning view-model tests are listed as impl-detail naming the gap (BackupService.DeleteArchive for 01-20), not omitted, so every class can read ingested
- [Phase 01]: 01-17: wave-5 pages stay unindexed until 01-18 merges their returns; strict lint cannot reach 0 errors in 01-17 alone
- [Phase 01]: 01-24: claims no v1 test pins (empty folders lost across a restore, walk root entered when it is a link) are worded as code readings; source pages say they were written from research notes and name no URL when none is recorded
- [Phase 01]: 01-18: inventory rows name the engine page first and keep BHV-UI prose links; UIA-047 needs a v2 diagnostic hook and is blocked, not passed, without one
- [Phase 01]: Eight case pages for user-visible or long-diagnosis defects; 13 of 61 fix commits listed as too small with a reason
- [Phase 01]: Two extra pitfalls (overlapping backup and save folders, verification must be independent) for classes with several fixes
- [Phase 01]: Commit 030053d subject claims duplicate zip entry names are tolerated but the diff and v1.0.2 line 689 show otherwise; page records it as inference
- [Phase 01]: 01-20: a game id absent from the catalog is not tested; the neutral outcomes have no code for it (Phase 2 to decide)
- [Phase 01]: 01-20: the three OD1 backup failure texts stay unmapped and fail closed; V1Driver message rules are reviewed in concepts/v1-driver-mapping.md

v2.0 Phase 2 (Skeleton and contracts) planning decisions (RESEARCH open questions A-H, all resolved in the plans):
- [Phase 02]: Windows-literal Paths tests skip on the Linux leg with `platform: windows-paths`; the Windows leg proves them (A, plan 02-15)
- [Phase 02]: Registry ban in every v2 project incl. test projects; mutation and time bans in Core and App only; UI bans in App only; `legacy/` gets none (B, plan 02-03)
- [Phase 02]: `tests/SavegameBunker.FixtureGen` moves to `legacy/SavegameBunker.FixtureGen` instead of a named ARCH-02 exception (C/A11, plan 02-14; open to the cross-AI review)
- [Phase 02]: `OpenSharedRead` sits on `IFileOperations` as an uncounted `[NonMutating]` member; it never takes a call index (D, plan 02-08)
- [Phase 02]: `CreateArchive` takes a payload with per-entry openers and a manifest callback fed the packed lengths and SHA-256; phase 4 implements the callback (E, plan 02-08)
- [Phase 02]: Microsoft.Extensions.TimeProvider.Testing 10.11.1, matching the LTS band (F, plan 02-02)
- [Phase 02]: Every ARCH-07 leaf is copied in this phase (Core leaves 02-07/02-09, App leaves 02-10), not deferred to its first consumer (G)
- [Phase 02]: `EngineServices` exposes a public `Paths` member so the Paths slice runs through the one wiring function (A13, plans 02-01/02-12)
- [Phase 02]: `GameId` and `ArchiveName` return null for invalid input; the caller owns the error code. The reserved-name set adds COM0, LPT0, CONIN$, CONOUT$ and is shared with archive entry names (A6, plan 02-07)
- [Phase 02]: `Styles.xaml` and the icon dictionaries are copied byte-identical to `legacy/` (plan 02-10); cleanup waits for phases 7-8
- [Phase 02]: 02-01: PathResolver keeps v1's Path.IsPathRooted check; Linux is no oracle for Windows path syntax
- [Phase 02]: 02-01: PathResolver carries private Normalize/IsSameOrInside until plan 02-07 supplies the shared Windows path comparer
- [Phase 02]: 02-01: pending skips are legal only in _V2 classes for slices in scripts/skip-allowance.json; -MinV2Results guards an undiscovered V2 project
- [Phase 02]: 02-14: v1 lives in legacy/ chained to root props only; rename check baselined at pre-move HEAD 22e708e, not 3bb1003, after owner known-games commits
- [Phase 02]: 02-14: wiki @v1.0.2 refs and V1Driver provenance strings keep old src/ and tests/ paths (tag-pinned); test.yml cache key left to plan 02-13
- [Phase 02]: 02-15: windows-paths skips go only on Paths tests that fail on Linux (BHV-PATHS-001..004, 006, 012, 019, 020, 029); backslash-bearing tests whose assertion holds on any host (005, 007..010) stay live, and 027/028 wait for plan 02-07
- [Phase 02]: 02-15: one ContractCompleteness.FindProblems(contracts, candidates, suffix) serves the _V1 and _V2 guards
- [Phase 02]: 02-02: CA1849 suppressed for Acceptance/Contracts only; other test-code findings fixed or suppressed per file with a reason comment above each severity line
- [Phase 02]: 02-02: ShippedPackageTests expected-set map has only the Core row; plan 02-16 must add the App row with the App project
- [Phase 02]: 02-16: CA1724 (App vs namespace SavegameBunker.App) and CA1031 (OnStartup last-resort catch) suppressed for App.xaml.cs only, via src/.editorconfig with reasons
- [Phase 02]: 02-16: MainWindow takes the engine from the composition root; StartupErrorBox (MessageBoxW) is the only pre-window message path
- [Phase 02]: Plan 02-03: BannedSymbols and ReadOnlyApis comments use // because the analyzer reads a # line as an entry (bare # twice is RS0031)
- [Phase 02]: Plan 02-03: A T: ban flags typeof and construction only, so every FileStream member is banned directly next to T:System.IO.FileStream
- [Phase 02]: Plan 02-03: Ban-list sets are disjoint: Mutations, Time, CoreEnvironment and ReadOnlyApis classify each of 443 universe IDs once
- [Phase 02]: Plan 02-03: Fixture projects import the root props directly and pick lists in Directory.Build.targets by ApiBanProfile
- [Phase 02]: 02-04: guards read // as the only list comment; a # line is an entry because the analyzer reads it as one
- [Phase 02]: 02-04: RS0030 source scan exempts only the Core.Tests Guards folder; a pragma without ids counts as silencing RS0030
- [Phase 02]: 02-04: App.Tests links BanEntry, DocIdUniverse and RepoPaths from Core.Tests so the Ui list resolves where WPF loads
- [Phase 02]: 02-05: OutcomeShapeTests exempts Deconstruct from the out-parameter rule (positional records carry one); cleanup exceptions are dropped unless the body returned normally, with CA1031 off for Cancellable.cs only
- [Phase 02]: 02-05: ProgressThrottle serves one operation, measures the interval from the last forwarded report and forwards under its lock; IsFinal is the producer's flag, never inferred from byte counts
- [Phase 02]: 02-06: Windows canonicalizer walks up only on file-not-found and path-not-found; every other open failure returns null (fail closed)
- [Phase 02]: 02-06: a missing path that is a dangling link is followed to its target in both canonicalizers (bounded to 40 hops)
- [Phase 02]: 02-06: App Infrastructure reads links via static Directory/File.ResolveLinkTarget, since the exempt-folder scan forbids naming DirectoryInfo there
- [Phase 02]: 02-06: shared contract namespace is SavegameBunker.Tests.SharedContracts (CA1716 rejects 'Shared')
- [Phase 02]: 02-07: a letter-plus-colon entry name (C:x, a:b) reports ArchiveEntryRooted; colons elsewhere are InvalidCharacter
- [Phase 02]: 02-07: numeric ArchiveName sequence order and TakenAt-from-name are documented v2 rules; WindowsPathComparer never throws on unpaired surrogates
- [Phase 02]: 02-08: calls after a crash take no index and are not logged; archive create and extract refuse .savegamebunker entries and comparer duplicates up front
- [Phase 02]: 02-08: IProgress<long> on CreateArchive and ExtractArchive reports cumulative bytes; ZIP times come from the payload, local digits, clamped 1980..2107
- [Phase 02]: 02-09: WikiUrl keeps IsAllowed beside ForGame (ported v1 tests assert it; App OpenHttps needs the allowlist)
- [Phase 02]: 02-09: ReparseRules lets IO exceptions propagate; an unreadable path is never content, link or empty (BAK-08)
- [Phase 02]: 02-10: App.xaml carries v1's accent and severity brushes because Styles.xaml refers to them; RelativeTimeConverter is registered as RelTime with a TimeProvider Clock defaulting to the system clock
- [Phase 02]: 02-10: DriveHints and HelpPath live in App/Platform (no RS0030 exemption); v1 catch-all blocks were narrowed or dropped instead of suppressing CA1031
- [Phase 02]: 02-11: Match is the exhaustive form for outcome unions (private protected base, internal case constructors, factories only); RestoreGate.MayContinue is the single restore-continuation rule
- [Phase 02]: 02-11: RestoreAsync's confirm callback is the queue's confirmation (OperationContext.AwaitConfirmationAsync, plan 02-12); RestorePlan is deferred to phase 5 as an extension of RestoreRequest
- [Phase 02]: Plan 02-12: OperationQueue delivers to the observer through an outbox drained by one deliverer outside the lock; observer exceptions are swallowed and TryStart may return before the observer has seen the new state
- [Phase 02]: Plan 02-12: Drained completes only when the queue is idle and every notification has been delivered
- [Phase 02]: Plan 02-12: A user operation during a StatusSweep pre-empts it cooperatively; the successor starts without an Idle state in between and the sweep re-runs after the user operation; a Busy sweep is dropped, not remembered
- [Phase 02]: Plan 02-12: Core exposes its internals to SavegameBunker.App.Tests so AppCompositionTests can assert the engine's wired implementations
- [Phase 02]: Plan 02-13: the Linux CI job builds and tests Core.Tests and Acceptance by project path, never the solution; both jobs gate with -MinV2Results 1 and Windows adds -MinV1Results 1; CiWorkflowTests keeps triggers, runners, SHA pins and gate flags honest
- [Phase 03]: LayoutChecker.ResolveTimeLimit stays 3 s (spike 02: healthy resolves at most 15 ms, a dead share 21 s)
- [Phase 03]: A catalog save proceeds on an Unknown layout verdict; an Overlap on a new or changed game refuses the save (CAT-04)
- [Phase 03]: D-06 blocks saves on per-entry problems only; an unresolvable backupRoot is reported but does not block
- [Phase 03]: V2Driver maps a null stamp to one cached session per path and repeats a CatalogChangedExternally refusal once after the D-02 reload
- [Phase 03]: CatalogChangedExternally text ends at 'new contents.'; Phase 7 composes the repeat sentence from CatalogSaveResult.Edit
- [Phase 03]: 03-02: Windows-only path spellings are proven in App.Tests; the guard factory returns Mutex? (null = held); the open-catalog marker is best effort and a crash-stale marker is accepted
- [Phase 4]: Plan checker warning (per-plan context estimate 110k-160k > 100k, low confidence) accepted without revision; split 04-05/04-06 only if context degrades in execution. Owner to confirm planner assumptions A1-A11, D-P1, D-R1 (04 plans).
- [Phase 4]: A1: v2 manifests compare times exactly (DiffOptions.ManifestMetadata, tolerance zero); owner to confirm — A false alarm costs one Backup press; a tolerance could call a same-length edit up to date
- [Phase 4]: A8: NotFullyChecked counts as needing a backup in BackupNeed.Of — A bulk run never skips a game whose data was not fully read
- [Phase 4]: A11: Diff compares empty directories; one on one side only is Added or Removed — A restore of the archive would not reproduce it; status is a hint so the cost is a false changed
- [Phase 4]: 04-02: manifest paths must be in canonical forward-slash spelling and every manifest path list goes through ArchiveEntryPath; a null list entry is refused
- [Phase 4]: 04-02: BackupNoteKind.LeftOutFolder replaces the planned ReservedFolderSkipped name (CA1700 bans Reserved in identifiers)
- [Phase 4]: 04-03: a walked name ArchiveEntryPath refuses (or a case duplicate) is recorded in Snapshot.Unreadable under its raw name, never listed; the 04-05 writer must map it to a manifest-valid path before writing skipped (the parser also refuses '.')
- [Phase 4]: 04-03: the walk uses FileSystemEnumerable because FileSystemInfo.Attributes and LastWriteTimeUtc are banned in Core; assumption A3 stands (only 0x8007016A is CloudUnavailable)
- [Phase 04]: StoredArchive, not ArchiveName, is the listing type because a renamed .zip has no parsed name; Phase 5's RestoreRequest must accept it
- [Phase 04]: A reserved folder in any spelling makes an archive v2; a missing, duplicated, oversized or broken manifest is ArchiveManifestInvalid, never legacy
- [Phase 04]: Archive opens retry only sharing violations, on the injected clock, bounded by MaxAttempts; every other failure is attempted once and maps to one code
- [Phase 04]: A6: legacy name stamps are read in TimeProvider.LocalTimeZone; ambiguous resolves to the earlier instant, a gap stamp moves forward one hour
- [Phase 4]: 04-05: raw walk names the archive rules refuse are written to the manifest skipped list as the single marker .savegamebunker/unrepresentable (reason other)
- [Phase 4]: 04-05: verifier refusal reasons travel in OperationError.Detail; ArchiveCorrupt keeps its single path parameter
- [Phase 4]: 04-05: compression stays Optimal (A2): Fastest meets the rule only on incompressible data; measurement is synthetic, owner may re-run on real saves
- [Phase 4]: 04-05: A4 holds: 65,536 entries write and verify as Zip64 (Windows 51 s test, Linux about 16 s)
- [Phase 04]: D-P1: ProgressThrottle gains an optional byte step per phase (stepsPerPhase, 0 = off) and ReportPhaseEnd; BackupEngine uses 100 ms and 16 steps. Reversible; rejected an unthrottled side channel (CONT-07).
- [Phase 04]: EnsureBackup create path honours AllowPartial=false (OD20): SaveFilesUnreadable before any write, and the staging file is deleted when the pack skipped a file.
- [Phase 04]: D-R1: the reuse candidate is the newest archive in the listing and only if it is a complete v2 archive with a parsed name; a newer -partial, legacy, renamed or broken-manifest archive leads to a new archive. Reversible, owner to confirm
- [Phase 04]: 04-07: BAK-07 'Back up anyway' is EnsureBackupOptions.ForBackupAnyway (AllowReuse false); it skips only the reuse decision and still verifies. Owner to confirm; the row-menu entry is Phase 7
- [Phase 04]: 04-07: ProvenEqualCache remembers only a finished Reused (content equal and payload read back), one proof per game and archive; WindowsPathComparer.Canonical (NFC, upper case) is the shared key form
- [Phase 04]: 04-08 D-S1: an archive folder that cannot be listed reads BackupFolderNotAvailable, not NeverBackedUp; elapsed for Changed is measured on the absolute time line from the baseline instant
- [Phase 04]: 04-09 A7: a folder whose files are all unreadable is not offered by the known-games scan (owner assumption, one condition in KnownGamesScanner.ScanAsync)
- [Phase 04]: 04-09: the archive relocator compares its roots as absolute paths, not through links; content comparison keeps a linked overlap harmless and Phase 7's resolved-path pre-check can refuse it by name
- [Phase 4]: 04-10: Phase 4 exit measured at 306 of 357 on Windows (271 on the Linux leg, platform skips); two Windows-only acceptance rows got Linux skip guards (77f31f0)
- [Phase 05]: 05-01: a coverage value counts only for a verified archive with exactly one aside folder; Decide normalises every other C to NotChecked
- [Phase 05]: 05-01: a parent ACL denial and a held file both end as IOException 0x80070005 on windows-latest, so the 05-03 classifier cannot tell them apart by HResult
- [Phase 05]: 05-02: the journal folder reaches Core through AppLocations.LocalDataRoot/journals, so EngineServices.Create keeps its five parameters
- [Phase 05]: 05-02: a read error on one journal file lists it Invalid, not the whole folder unreadable, so KeepFolders can still end a block
- [Phase 05]: 05-03: folder-move retry set is {0x0005,0x0020,0x0021} on HResult & 0xFFFF for MoveDirectoryAsync only; a lasting ACL denial is retried like a held file (about 0.8 s)
- [Phase 05]: 05-03: extraction bound lives in ExtractOneAsync (Length + 1 bytes); shared CopyAsync stays unbounded so backups are not capped
- [Phase 5]: 05-04: a failed move-aside is Failed(SaveFolderInUse) with staging and journal removed; later swap failures keep journal and folders as FailedPendingRecovery(SwapFailed) until 05-06 routes them through the table
- [Phase 5]: 05-04: step 17a reads the safety manifest via ArchiveStore.List plus ReadManifestAsync; a gone safety archive, an unreadable manifest or any non-Covered answer keeps the old folder as the Restored leftover
- [Phase 5]: 05-04: a manifest entry in the reserved .savegamebunker area is refused before the question (ArchiveManifestInvalid) until the 05-05 inspector takes the check over
- [Phase 05]: 05-05: the inspector is the one pre-question archive read; a refusal is definitive, a read failure is inconclusive and is inspected again after the safety copy
- [Phase 05]: 05-05: legacy archives are verified by CRC-32 and length of each extracted file against the central directory, because .NET 10 does not check an entry CRC on read
- [Phase 05]: 05-08: older-archive match runs after the baseline comparison fails, also when the newest archive is partial; InstantSlack 1 h 1 s, cap 20 manifest reads
- [Phase 05]: 05-06: a swap failure calls RestoreRecoveryTable.Decide on FolderObserver presence; R3 runs PutOldBack in-process, R7 and every other prompted row touch nothing, and LiveExistedBefore false is silent CleanStaging (R8 or R2)
- [Phase 05]: 05-09: RestoreRecovery reads journal+disk only (no catalog); LeftoverScanner is the catalog leftover report; delete uses FolderObserver not Directory.Exists
- [Phase 05]: 05-07: restore swaps at the resolved link target and re-resolves immediately before the swap; V2Driver.RestoreAsync drives EngineServices.Restore. BHV-RESTORE-019 skips on Linux (`platform: file-lock`); Windows still asserts SwapFailed.
- [Phase 05]: A drill crash is Process.Kill on itself, never Environment.FailFast, which pops a Windows error dialog on the owner's machine
- [Phase 05]: restore-crash move-in dies with the move-in still to do; recover-crash move-in dies after it
- [Phase 05]: 05-11: the Phase 5 exit figure is 354 of 357 _V2 results (315 on Linux), none pending; the 355 of 358 recorded at e6a455e was wrong
- [Phase 05]: 05-11: planner defaults of Phase 5 are recorded for owner confirmation; a second-family review of the restore stays an open owner question
- [Phase 07]: Start enablement is a pure function of OperationState: Idle, or a running StatusSweep nobody cancelled (PA-13); Cancel only for a running non-sweep kind
- [Phase 07]: ShellViewModel attaches its QueueBridge in its constructor and posts the initial list through IUiDispatcher, so rows are only written on the UI thread
- [Phase 07]: WpfDispatcher is created through ForCurrentThread() because RS0030 bans System.Windows.Threading outside Views and Infrastructure
- [Phase 07]: 07-02: the skipped count is filled in StatusEngine on the baseline path and the legacy-rule path, because a first-ever partial v2 backup has no complete baseline
- [Phase 07]: 07-02: StatusChecked is a class carrying a StatusReport (CS8864 forbids a record deriving from GameOutcome); 07-PATTERNS.md said otherwise
- [Phase 07]: 07-02: ProbeRoot gives no answer for access denied (Directory.Exists does not throw for it); IsRootReachable is ProbeRoot == Available
- [Phase 07]: 07-03: the resolved-path check of two backup roots runs only when the old root exists, so a missing or offline old root keeps BackupRootUnavailable and the offline answers
- [Phase 07]: 07-03: a same-named archive at the new root counts as present by game folder and file name (OrdinalIgnoreCase) whatever its bytes; the copy never replaces it
- [Phase 07]: SettingsStore reads strictly: comments, trailing commas, zero bytes and unreadable files are unparsable and never written
- [Phase 07]: Settings window numbers valid within +-100000, size from 1 (planner default, owner to confirm)
- [Phase 07]: FileLog rotation names savegamebunker-yyyyMMddTHHmmssfff.log with a counter after the highest of the same stamp; active plus four newest kept
- [Phase 07]: Relative times count days, weeks and months on local dates; the absolute date takes the day, month, year order of the culture's short date
- [Phase 07]: GameState decides in the order path error, overlap, layout unknown, root offline or missing, root not chosen, verdict; Current is the only counted state
- [Phase 07]: Not fully checked has urgency 3 with Changed per the section 3 amendment; a game in Checking has no group (07-06 keeps its last one)
- [Phase 07]: The two severity brushes stay in App.xaml and ThemeTokens sets their Color on every theme switch, because a DynamicResource inside a dictionary brush is read once
- [Phase 07]: 07-06: one queued sweep fills the rows and a pre-empted sweep skips checked games; unknown and blocked games are counted in words in the band, never in the backed-up number; progress is judged against the current operation id on the UI thread
- [Phase 07]: The window is one UserControl per zone over its own view model; the list groups on Group only, virtualises while grouped and keeps its selection in the view model
- [Phase 07]: Menus share one GameMenu resource whose items reach the shell through PlacementTarget.Tag and take the row as CommandParameter; a shortcut acts on the selection
- [Phase 07]: Every dialog is a DialogRequest answered with a button id through one DialogHost; one gate flag, set before the show and cleared before the answer, makes the start rule refuse (O-01)
- [Phase 07]: ShellPlatform is the one place that starts a process; it opens only a folder or a .json file and shows any other file in Explorer
- [Phase 07]: 07-08: a bulk run's result is the band's verdict with caption and buttons replaced by the five counts, failed names, Show in folder and a close button; it ends at dismiss or the next operation
- [Phase 07]: 07-08: blocked = Layout* codes and BackupRootUnavailable, every other Failed is failed; BulkSummary tests walk every ErrorCode
- [Phase 07]: 07-09: the lock after an open interrupted restore disables Restore only, never Back up; nothing closes the window in the final step and the 10 s bound never applies there
- [Phase 07]: 07-09: OperationContext.LeaveFinishing added to Core so a bulk restore leaves the final step after each game
- [Phase 07]: Recovery scans outside the queue and runs one Recovery operation only when there is something to ask; one operation covers every question of a start
- [Phase 07]: The reminder waits on StatusSweep.WhenSettledAsync and is skipped after any earlier dialog of the start or with an unreachable backup folder
- [Phase 07]: A journal that names a game without a row locks that game for a later list; a journal that names no game locks no row
- [Phase 07]: 07-11: the copy to a new backup folder switches the list only after its dialog is gone and the report has no problem; Keep current folder is the default of the problems dialog; nothing in the old folder is ever deleted
- [Phase 07]: 07-12: window state and settings are read at start with a 500 ms bound and saved at exit within the one 2 s bound; a setting never chooses which list loads
- [Phase 07]: 07-12: Reopen runs a second StartupFlow without recovery, settings snackbar and reminder; the start never reads the offer
- [Phase 07]: 07-12: FileLog.EnsureFolderAsync added to Core so Open log folder works before the first entry
- [Phase 07]: 07-12: every unexpected failure becomes one report dialog with the whole exception in the log at Error
- [Phase 07]: 07-13: the leftover scan runs beside the check of the games; the reminder still waits for both
- [Phase 07]: 07-13: a restore of a v1 archive reads Changed (known limit, BHV-STATUS-146); the drill pins it and the owner decides whether the upgrade path should say otherwise
- [Phase 07]: 07-13: items of the acceptance script for surfaces Phase 8 builds stay in the script with a Status line
- [Phase 08]: owner 2026-12-21: the theme choice stays session-only, as in v1 (08-CONTEXT D-01)
- [Phase 08]: owner 2026-12-21: the restore picker refuses to delete an archive while the game has an open restore journal (08-CONTEXT D-02)
- [Phase 08]: Add a game checks its folder through the existing ProbeSaveFolderAsync with an unused id; ShellEngine adds a game the catalog does not hold to the layout check. Every Phase 8 flow is a class over ShellContext.
- [Phase 08]: Scaling is checked with a LayoutTransform on the window content and popup roots; a higher root DPI changes no layout and was rejected (08-02)
- [Phase 08]: A tall dialog scrolls only between title and buttons; the one template and the one dialog host do it for every dialog (08-02)
- [Phase 08]: 08-03: scan progress is counted and reported under one lock, so reports stay in order; no report after a cancel
- [Phase 08]: 08-03: ScanProgress.Total is the number of folders walked; 06-UI-SPEC section 9 says table size, 08-08 decides what the dialog shows
- [Phase 08]: Add a game suggestions: ui:AutoSuggestBox rejected by the spike (Down then Enter throws), so a text box with a popup list
- [Phase 08]: A known game name typed exactly fills folder and table id and keeps the typed text (owner may revise at acceptance)
- [Phase 08]: 08-05: the PCGamingWiki link replaces a typed save folder only when the known game has a folder here; a lookup that did not open is said in the dialog
- [Phase 08]: 08-06: a dragged folder is answered on the Preview drag events and checked on the thread pool; a Leave takes effect one UI turn later so a move between children does not flicker
- [Phase 08]: 08-07: the list selects the successor at the moment of removal; no successor is remembered across the dialog, and a removal that leaves one tick ends the multi-select
- [Phase 08]: Find games: the count of known games shown is the size of the bundled table; entries the scan settles without a folder walk count as checked. Core unchanged
- [Phase 08]: Find games: Cancel wins over a scan that ends in the same moment (no results, nothing written); until 08-10 a scan without hits closes the dialog and shows the snackbar 'No new games found'
- [Phase 08]: 08-09: the verdict band shows no scan (UI-SPEC section 4 has no such state); the scan has its own dialog
- [Phase 08]: 08-09: Enter on a tick box in a dialog presses the default button, because a tick box does nothing on Enter
- [Phase 08]: 08-10: the two left-out rows of Find games share one line and an open row tells in the place of the list; two stacked Expanders do not fit at 150 percent in the smallest window
- [Phase 08]: 08-10: a catalog change that returns null writes nothing; a content dialog asks for 497 units so it is not cut at a display scale of 150 percent
- [Phase 08]: 08-11: DeleteArchiveAsync compares the path as text with the listing (case ignored, never resolved) and deletes the listed path; an unreadable folder or backup root is not reported as not found
- [Phase 08]: 08-12: a journal the reader refuses also refuses deleting, for every game; a never-published .json.tmp does not
- [Phase 08]: 08-12: a Delete shows no band state; the delete button follows the last probe of the backup folder and stays on for a game with an open restore
- [Phase 08]: Theme choice lives for the session (D-01): UnWatch for Light or Dark, Watch again for Follow Windows; A2 held
- [Phase 08]: ThemeTokens reloads the library theme dictionary when the accent changes, else primary buttons keep the previous accent
- [Phase 08]: About opens the user guide offline first; the guide link has its own address rule over the one web start of ShellPlatform, which takes the process start as an argument so tests start nothing
- [Phase 08]: The v2 build ships no help folder, so the guide link always opens the web guide until the Phase 9 release build packs it
- [Phase 08]: A game that leaves the visible list is unselected, also when a reread list renames it out of the search, so a shortcut acts only on the focused game in view (08-15)
- [Phase 08]: Every dialog and popup has a scaling check; menus have no scroll area, so a work area under about 600 units cuts the Settings menu at 150 percent (08-15, unowned)
- [Phase 08]: 08-16: SPEC.md and DECISIONS.md describe the Phase 8 window; D-01 is noted on the settings.json row (no session-only theme entry existed); README keeps v1 wording until the Phase 9 cutover
- [Phase 08]: 08-17: the acceptance script shows the D-02 delete refusal with a test journal file and with a restore ended during extraction; both are read from the code and are owner checks
- [Phase 08]: 08-18: both delete refusals say to close the app and start it again; an unfinished restore and an unreadable record are only looked after at the start
- [Phase 08]: 08-18: the status bar takes the backup folder from the read of the games list; free space follows with the check
- [Phase 09]: 09-01: the v1-over-v2 fixture generator built from a git archive copy of the two projects, so nothing was written into legacy/
- [Phase 09]: 09-01: Restore_Prompt_StaleManifest is a draft in UI-SPEC section 16 until the Phase 9 checkpoint
- [Phase 09]: v2 restores a v1 backup with a stale manifest only in two shapes (changed saves: newer than the manifest, not newer than the archive name; or only empty folders missing), both with no folder entry and v1 walk order (D-04, 09-02)
- [Phase 09]: 09-13 must list in 09-UAT.md the three kinds of archive the D-04 rule still lets through (BHV-RESTORE-162); its case 6 names only the question
- [Phase 09]: 09-03: the status reads a manifest only when it fits its ZIP and is not recognised as a v1 backup with a stale list; otherwise it counts as unreadable (D-04)
- [Phase 09]: 09-03: branch-only hashes in tracked documents are replaced by plan summaries and reviews (D-08), so the history options of D-02 keep wiki lint green
- [Phase 09]: No PackageId is set on the App project: restore and build reported no clash with the legacy project of the same assembly name (09-04)
- [Phase 09]: Every text file except the solution is checked out with LF; the release exe is SavegameBunker.exe from src/SavegameBunker.App, version 2.0.0 (09-04)
- [Phase 09]: The release build no longer builds the whole solution before the publish; test.yml covers it
- [Phase 09]: release, attest and pages have never run in their new form; 09-15 checks what the owner's tag publishes
- [Phase 09]: 09-06: SPEC.md first half is one v2 text; where old text and code disagreed it describes the code, nine cases listed in 09-06-SUMMARY for the owner
- [Phase 09]: SPEC.md describes v2 to its end; where an old sentence and the code disagreed it now describes the code (cases for the owner in 09-07-SUMMARY, hardware wording marked as draft until 09-13)
- [Phase 09]: No decision row needed a change for D-04; DECISIONS.md holds the cutover rows and no open marker
- [Phase 09]: The free-space figure of the build machine is removed from docs/screenshot.png; dates in the picture follow the capturing PC, a retake on en-US would change that
- [Phase 09]: User guide: bold marks only app texts, keys and the SmartScreen words; 09-10 takes the German texts by the keys listed in 09-09-SUMMARY
- [Phase 09]: German guide shows the SmartScreen words of a German Windows with the English ones in brackets, and the app's example date in German form
- [Phase 09]: v1 is deleted; the self-tests of ContractCompleteness moved from the V1 project to ContractCompletenessV2Tests (09-11)
- [Phase 09]: FixtureGen and V1Driver are not part of the tag v1.0.2: after 09-11 they exist only in the history of dev/refactoring, which the D-02 history options would condense (09-11, for 09-13)
- [Phase 09]: 09-12: the owner file recommends squashing the history into seven ranges and keeping origin/dev/refactoring
- [Phase 09]: 09-12: missing safety-copy and incomplete marks in the backup list are put to the owner, not added

## Pending Todos

None. Open ideas and accepted limitations are tracked in `.planning/WISHLIST.md`.

## Accumulated Context

### Roadmap Evolution

- 2026-12-08 — Milestone v2.0 roadmap created: nine phases (1–9) fixed by the owner
  (`.planning/MILESTONE-CONTEXT.md` §4), all 85 requirements mapped, none orphaned. One placement
  adjustment: RST-08 (interrupted-restore prompt) sits in Phase 7 with the other UI, while Phase 5
  fixes what the prompt shows; see ROADMAP.md "Placement notes". Phase directories are `01-…` to
  `09-…`; v1.0.1's `01-…`/`02-…` are archived under `.planning/milestones/v1.0.1-phases/`.
- 2026-11-18 — Phase 2 backlog revised after a code check: item 0 added (save subfolders
  pruned when the save folder sits inside the backup root), causes of items 1–3 corrected,
  items 8, 10, 12, 13, 17, 18 and the empty-state part of 20 dropped with reasons.
- 2026-11-18 — Phase 2 added: Audit follow-ups (startup prompt arming race, first-run
  concurrent bulk backup, two load-flaky tests) from the 2026-11-18 audit scan.
- 2026-11-17 — Milestone v1.0.1 (post-release hardening) started. Phase 1 added: Bugfixing &
  Refactoring — remaining R2 audit defects (rename-cap message, Scan skip-surfacing, service
  never-throw contract) + incremental behavior-locked MainViewModel split (Plans 01→05:
  baseline test pin → pure helpers → bulk-backup coordinator → status-sweep coordinator →
  row-actions service → rest form). Deferred to Future: opt-in games-library update,
  Authenticode signing.

### Open design points for phase plans (v2.0)

Settled inside the named phase's plan or discussion, not before:

- `.planning/config.json` has `parallelization: 4` and `use_worktrees: true` (2026-12-08), so
  Phase 1 can port tests file by file in parallel worktrees.
- Phase 3 plan, decided in 03-01 Task 1 (spike 02, `.planning/spikes/02-catalog-paths-and-mutex/`): the
  `Acceptance` project does not reference App, so the suite still runs on Linux with
  `PortablePathCanonicalizer`. Junction, `subst`, 8.3 and SMB-loopback spellings are proven in
  `App.Tests` through `AppComposition.CreateEngine().Layout`, the same Core `LayoutChecker` with the real
  `WindowsPathCanonicalizer`. `ResolveTimeLimit` stays 3 s (a dead share blocked one resolve for 21 s).
- Phase 4 plan: time tolerance for v2 manifests on exFAT/FAT32 (status hint only; skip decisions
  use full content equality). SETTLED by A1 (exact time compare, tolerance zero), pending owner
  confirmation; see "Owner assumptions to confirm (Phase 4)" below.
- Phase 5 plan: full versus cheap verification of the safety archive at recovery (research
  recommends full). SETTLED: full (`ArchiveVerifier`, plan 05-09).
- Owner, 2026-12-12: `legacy/`, `V1Driver` and `Acceptance.V1` stay until Phase 9 (cutover) instead of being deleted at Phase 5's exit; ROADMAP and CLAUDE.md updated. Phase 5 planning decisions D-01 to D-12, accepted on the owner's delegation, are in `phases/05-restore/05-DECISION-INPUTS.md`.
- Phase 7 plan, owner, 2026-12-12: the copy and placement for the restore and recovery gaps in `06-UI-SPEC.md` are approved in `phases/05-restore/05-DECISION-INPUTS.md` section F. Move them into the UI spec before building; leftovers show as an InfoBar on the game, not as a startup dialog.
- Phase 7 and 8 plans, owner, 2026-12-12: 17 further mismatches between `06-UI-SPEC.md`, the requirements and Core are settled in the same file, section G (G1 to G17). G5, G14, G15 and G16 need code changes outside the views.
- Phase 5 plan, from spike 01 (`.planning/spikes/01-restore-swap/`, 2026-12-10): the contract held.
  (a) Add 0x80070005 to the `MoveDirectoryAsync` retry set, because a file held open in the folder
  is ACCESS_DENIED whatever the share mode. (b) A failed aside delete leaves a half-deleted
  `-old-` folder, so "Put old saves back" must never draw on `old` in the `live + old` state, which
  contradicts PITFALLS M-07. Recommended: rename the aside folder to `-restore-trash-<id>` before
  deleting it.
- Phase 6: the status word, "backed up" versus "protected" (research recommends "backed up").
- Phase 5 recovery state table exists in `phases/05-restore/05-01-PLAN.md` (D-12): Phase 7 may now cast the recovery cards' visibility rules from it; UI-SPEC follow-ups of 05-DECISION-INPUTS section E stay open for Phase 7, plus the KeepFolders action the cross-AI review added (it extends RST-08's list).
- **E1** `06-UI-SPEC.md` §9 recovery card "Put old saves back": it uses the old folder while that is complete, else the verified safety archive, as the decision's `PutOldBackFrom` says; visibility comes from the state table.
- **E2** §6 backup-row note: session-only (D-06).
- **E3** Missing copy (restored with a leftover, startup leftover report and its slot in §12.5, restore failure title, safety copy stopped the restore): approved texts and placement are in `05-DECISION-INPUTS.md` section F.
- **E4** §14 open item "Open folder": resolved by D-07 (the assessment exposes the path).
- **E5** §3 post-restore status: backed by D-04 (`StatusVerdict.MatchedArchive`).
- **E6** KeepFolders on every recovery card: see section F.
- **E7** Copy for `SavesChangedDuringRestore`, `JournalFolderUnavailable` and `ArchiveGameMismatch` (the resx strings are provisional, D-08): see section F.
- **E8** Prompt note about links inside a save folder (the walker skips them; BHV-RESTORE-004): see section F, including its open Core change.
- **E9** The view model runs recovery scan and execute as a queued `Recovery` operation: see section F.

### Owner assumptions (Phase 4), accepted 2026-12-11

All are planner or executor defaults, accepted by Claude on the owner's delegation in the Phase 4 UAT
(2026-12-11, `04-UAT.md` test 1). Each is reversible; the alternative is one line. A3 stays narrow until
the deferred real-OneDrive check runs (before Phase 9).

- **A1, exact time:** v2 status compares the manifest's last-write time exactly (tolerance zero).
  Alternative: a tolerance for exFAT/FAT32, which could call a same-length edit up to date.
- **A2, compression:** archives stay at the Optimal level, measured on synthetic data. Alternative:
  Fastest, which met the speed rule only on incompressible data; re-run on real saves if wanted.
- **A3, cloud HResult set:** only 0x8007016A is CloudUnavailable; every other unknown failure is
  Other (still partial, never empty). Alternative: widen the set after a machine with an offline
  OneDrive shows the other codes (manual check in 04-VALIDATION.md has not run).
- **A4, Zip64:** 65,536 entries write and verify as Zip64 (Windows 51 s, Linux about 16 s). No
  alternative needed unless the owner wants a lower entry cap.
- **A6, local zone for legacy stamps:** v1 name stamps are read in the machine's local zone; an
  ambiguous stamp takes the earlier instant, a gap stamp moves forward one hour. Alternative: treat
  them as UTC.
- **A7, scan and unreadable folders:** the scan does not offer a folder whose files are all
  unreadable. Alternative: offer it (one condition in `KnownGamesScanner.ScanAsync`).
- **A8, not fully checked needs a backup:** `NotFullyChecked` counts as needing a backup, so a bulk
  run never skips a game whose data was not fully read. Alternative: treat it as up to date.
- **A11, empty folders:** Diff compares empty directories, so one on one side only is Added or
  Removed. Alternative: ignore them, which would hide a folder a restore does not reproduce.
- **D-P1, progress:** `ProgressThrottle` gets an optional byte step per phase and a phase-end report
  (100 ms, 16 steps). Alternative: an unthrottled side channel, rejected for CONT-07.
- **D-R1, reuse candidate:** reuse is decided only against the newest archive, and only if it is a
  complete v2 archive. Alternative: search back for the newest complete v2 archive (one condition),
  at the cost of a status that keeps reading "partial".
- **BAK-07 reading:** "Back up anyway" skips only the reuse decision and still verifies the new
  archive. Alternative: skip verification too (not recommended).
- **Relocator root check:** the relocator compares the two roots as absolute paths, not through
  links; the content comparison keeps a link harmless. Alternative: resolve links first (Phase 7 can
  call the layout pre-check on resolved paths).
- **Sweep on the reuse path:** the stale `*.zip.tmp` sweep runs before the reuse decision, so a
  "nothing changed" backup can delete a stale staging file of that game. Alternative: sweep only
  when a new archive is created.

A5 and A9 were absorbed into plans 04-03 and 04-02; A10 is the exit figure itself.

### Owner assumptions (Phase 5), planner defaults

Written 2026-12-16 at the phase exit. Each is a planner default, reversible, with its alternative, and has
a row in `docs/DECISIONS.md`. Items marked "owner" were decided on 2026-12-12 and need no confirmation.

- **A1, live plus trash:** cleaned silently under the same condition as live plus old (verified safety
  archive). Alternative: always prompt.
- **A2, journal position:** written after `EnsureBackup`, before the first restore mutation. Alternative:
  before `EnsureBackup`, which makes every safety-copy failure a recovery state.
- **D-11 (departure), journal folder:** `<AppLocations.LocalDataRoot>/journals` through the existing
  `Create` parameter. Alternative: a new parameter and a `CompositionTests` change.
- **D-02 (extension), restore request:** carries the caller's `CatalogLoad` and `OperationId` besides the
  `StoredArchive`. Alternative: the engine opens the catalog itself.
- **Restore id:** a GUID in the journal and folder names, not the operation id D-01 names. Alternative:
  the operation id, which restarts at 1 per process.
- **Inconclusive archives:** access denied, a lock and an offline cloud file do not refuse before the
  question; the inspection runs again after the safety copy. Alternative: refuse at once (breaks
  BHV-RESTORE-026).
- **Readability probe result:** the shape of `EnsureBackup`'s unreadable refusal (`Stopped` with
  `SaveFilesUnreadable`). Alternative: a separate `RestoreFailed` code.
- **Leftovers:** reported, never swept, v1's `-tmp-` folders included (research D13). Alternative: sweep
  `-tmp-` siblings as v1 did.
- **D-04, status:** older-archive match bounded by the newest live write and 20 manifest reads; a restored
  legacy archive and a FAT or exFAT save folder still read Changed. Alternative: persist the restored
  archive per game.
- **Folder-move retry set:** the low 16 bits {0x05, 0x20, 0x21} from the 05-01 recording. Alternative:
  whole-value matching.
- **Put back from the safety archive (D-01):** only in rows R8 and R9 with `LiveExistedBefore` and R10,
  only when Verified, at R10 only when the trash is Covered, and the trash is deleted only after the
  move-in. Alternative: also offer it in R3/R4 when old is present.
- **KeepFolders:** every recovery prompt offers "keep the folders, forget the journal", a fifth action
  beside RST-08's four. Alternative: no such action, which leaves R7, R11, R12, RU, RJ, RC and the
  unverified R8 to R10 as dead ends that block the game.
- **Aside coverage (owner):** every delete of an aside folder needs it provably in the safety copy: by
  metadata right after the move-aside (put back), by content after the move-in, and by content at
  recovery. Residual: from the hash of a file to its delete. Cost: one more read of the save set, which
  cannot be cancelled. Phase 7 copy must not call an `-old-` or `-trash-` leftover safe to delete.
- **Late writes:** a save written during the restore puts the old folder back and the restore fails with
  `SavesChangedDuringRestore`. Alternative: keep the changed folder as a named leftover and finish.
- **Staging verification:** tolerates 2 s on last-write times; content decides. Alternative: exact times,
  which refuses every NTFS-made archive on a FAT save volume.
- **FinishRestore at R3:** re-checks staging read-only against the restored archive first and needs that
  archive readable. Alternative: trust the check made before the move-aside.
- **Lone `.json.tmp`:** one that parses is a journal; the publish rename is not flushed. Alternative: a
  Windows-only folder flush through P/Invoke, outside the portable Core.
- **Another game's archive:** refused, also after a hand move or an id change. Alternative: accept it with
  a warning in the prompt.
- **Restore limits:** 100,000 files, 100,000 folder entries and 32 GiB apply to every archive, so a live
  folder over them gets a safety copy this app would refuse to restore. Alternative: refuse such restores
  before the question.
- **Partial archive unreadable at the question (2026-12-16):** restored, and the result says it was partial
  (`RestoreRestored.ArchiveIsComplete`). Alternative: ask a second time before the swap.
- **Status slack:** the older-archive search skips an archive only when its `Instant` plus 1 h 1 s is
  before the newest live write. Alternative: no time bound, the 20-read cap alone.
- **Flush:** each extracted file is flushed to disk. Alternative: no flush, which lets a power loss empty
  verified staging.
- **Failed final journal delete:** still `Restored`; the journal lands in R1 and blocks that target until
  startup discards it. Alternative: `FailedPendingRecovery`.
- **`ActiveRestores`:** an in-process registry keeps startup recovery away from a running restore.
  Alternative: only the Phase 7 queue rule.
- **Parent ACL denial:** IOException 0x80070005 like a held file, so it is retried and reported as
  `SaveFolderInUse`. Alternative: a distinct error code.
- **Throwing callbacks:** a throwing confirm propagates with nothing written; a throwing `onSwapBegin` is
  rethrown after staging and journal are deleted. Alternative: map both to `Failed`.
- **Aside re-check at recovery:** every action that deletes an aside folder computes coverage again by
  content right before its first mutation; anything but Covered stops it. Alternative: a metadata walk,
  which misses a write that keeps length and time.
- **Coverage precedence:** a missing or different file makes the folder NotCovered even when another file
  cannot be read. Alternative: NotChecked, which keeps FinishRestore at R3 over a known-uncovered file.
- **One deletion rule (owner):** an aside folder is deleted only when the Verified safety archive provably
  holds it, also after a click; FinishRestore at R3 without that proof keeps the old folder as a named
  leftover, and R5 and R6 then offer only KeepFolders. Phase 7's "Finish restore" card must say so.
- **No engine lock (owner):** the single-slot `OperationQueue` is the only lock between two restores of
  one target.
- **CI timeout (owner):** raise `timeout-minutes` in `test.yml` rather than shrink the sweep matrix. Not
  needed: no `.github` file changed in Phase 5.

Scope: no bulk restore API (D-09); the backup-row note "your saves from before the restore" is
session-only, with no manifest field (D-06); a completed swap has no undo; the recovery prompt UI is
Phase 7 (RST-08); `legacy/` stays until Phase 9 (D-10).

### Phase 5 note (from Phase 4)

`RestoreRequest` must accept a `StoredArchive` (or its path), not an `ArchiveName`: a renamed `.zip`
has no parsed name (RESEARCH F4).

From the Phase 4 deep review (decided 2026-12-11 on the owner's delegation, ledger in
`04-REVIEW-DISPOSITION.md`):

- **IN-04: done by plan 05-03.** The manual UAT row for the cloud placeholder case is "Tree delete of a
  folder that holds a cloud placeholder subfolder (IN-04)" in
  `phases/05-restore/05-VALIDATION.md`, not yet run; it is now in the Phase 7 UAT (ROADMAP, Phase 7 Process). Original note: `PhysicalFileOperations.DeleteTree` treats every reparse-flagged
  folder as a link and calls a non-recursive delete, so a populated OneDrive Files On-Demand folder
  fails with "directory not empty", although `ReparseRules` archives it as content. Fix it with
  `ReparseRules.IsDirectoryLink` before restore first calls `DeleteDirectoryAsync`. It was not fixed in
  Phase 4: the method has no caller yet, and no automated test can create a cloud folder. Add a
  OneDrive-redirected save folder to the Phase 5 UAT, next to the deferred Phase 4 OneDrive check.
- **Before Phase 7 (root change):** R2-IN-02 (flush the relocator copy before it is verified) and
  R2-IN-04 (a root that was never created reads as offline, so a first-time root change fails).
- **WR-01 kept as fixed:** an archive name whose stamp leaves the date range in the local zone is read
  as UTC, so it is listed and stays restorable. Ignoring such a file was rejected because it would hide
  an archive from the user.

## Blockers

- [Phase 08] Flaky on the Windows CI runner, once (2026-12-22, `90582a7`): `RobustnessContract_V2.A_failed_backup_leaves_the_same_driver_working` got Failed where Created was expected, after 4 s; the rerun of the same commit passed and so did six parallel local runs. Suspected, not proven: the 3 s limit of the path resolution (`LayoutChecker.ResolveTimeLimit`) on a loaded runner. If it comes back, record the error code first. Related, seen once locally on 2026-12-23: on a busy machine a resolve can still wait for a pool thread when its limit passes (`LayoutCheckerTests`, the outstanding-resolve test; the test now waits for the start). That supports the suspicion and does not prove it.
- Seen once locally (2026-12-28): `BackupFolderChooserTests.A_games_list_changed_while_the_dialog_was_open_names_the_act_shows_the_new_list_and_runs_no_backup` failed in a whole run and passed in every later run and in CI. Cause unknown.
- Seen once under load (2026-12-18, after 07-13): `RestoreContract_V2.A_restore_that_needs_no_safety_backup_still_reports_all_three_steps` failed, message not kept, not reproduced in 4 loaded runs.

**Not pursued in v1 (owner, 2026-12-07):** two suspected defects found while planning v2.0 (an
unreadable subfolder can make a save folder look empty, so restore skips the safety backup; a
save folder that is itself a junction is replaced by a real folder on restore). Neither is
reproduced or fixed in v1; v2.0 closes both by design (`.planning/MILESTONE-CONTEXT.md` C2, D5,
OD17).

**Concern (non-blocking, 2026-12-09):** the v1 test
`MainViewModelBusyTests.Two_overlapping_row_backups_keep_the_window_gated_until_the_last_one_finishes`
is intermittent: it failed 1 of 5 local Release runs of the full solution with "Timed out waiting for
the expected view model state" (`TestWait.WaitForAsync`, 3 s default). `tests/SavegameBunker.Tests`
stays byte-identical to `v1.0.2` until Phase 2 deletes it (ARCH-01), so it is not changed; its
behaviour is held by BHV-UI-002. A red CI run with only this failure is a re-run, not a regression. The concern
ends when plan 02-14 (wave 2) deletes `tests/SavegameBunker.Tests`.

None open. [Phase 02, Item 11] (restore picker delete confirmation hidden behind the modal
`RestorePickerWindow`) was fixed by `02-16-PLAN.md` (picker-owned `ContentDialogHost` +
`DialogService`) and confirmed with a real mouse click in UAT test 8 (2026-11-24).

## Session

**Last Date:** 2026-12-29T00:26:22.843Z
**Stopped At:** Completed 09-12-PLAN.md
**Resume File:** None

## Operator Next Steps

- Next: `/gsd-execute-phase 9` (Cutover). Plans 09-13 to 09-15 stop for the owner. Phase 7 was accepted by the owner on 2026-12-28; known points without a change are listed in `07-14-SUMMARY.md`.
- Phase 7 audits (2026-12-28): `07-SECURITY.md` (59 of 59 threats closed) and `07-REVIEW.md` (plans 07-08 to 07-13; five warnings fixed in `e94b56d`, four notes). A review of all of `src/` followed; its fourteen findings are fixed in `746d6cd`. Not done: the validation audit (`/gsd-validate-phase 7`; `07-VALIDATION.md` is a draft).
- From the interim review (2026-12-21): Phase 8 adds its flows as their own classes instead of widening `ShellStartup` (28 constructor parameters) and `ShellActions` (21).
- Phase 5 is complete (2026-12-16): verification passed 12/12, UAT 10 of 10. UAT tests 7, 9 and 10 were accepted without a test run and move to the Phase 7 UAT.
- Owner sign-offs open: confirm "Owner assumptions (Phase 5)"; decide whether a second-family review of the restore is still wanted; accept the two arrangement changes to the BHV-RESTORE-026 contract row (`c82e890`, `83f5786`).
- Phases 1 to 8 are complete.

## Performance Metrics

v2.0: no plans executed yet. v1.0.1 (archived):

| Plan | Duration | Tasks | Files |
|------|----------|-------|-------|
| Phase 01 P01 | 25min | 2 tasks | 1 files |
| Phase 01 P02 | 40min | 2 tasks | 4 files |
| Phase 01 P03 | 25min | 3 tasks | 6 files |
| Phase 01 P04 | 45min | 3 tasks | 9 files |
| Phase 01 P01 | 7 min | 2 tasks | 14 files |
| Phase 01 P22 | 11 min | 2 tasks | 20 files |
| Phase 01 P02 | 15 min | 3 tasks | 19 files |
| Phase 01 P03 | 9 min | 3 tasks | 12 files |
| Phase 01 P04 | 40 min | 3 tasks | 108 files |
| Phase 01 P05 | 15 min | 2 tasks | 26 files |
| Phase 01 P06 | 20 min | 2 tasks | 12 files |
| Phase 01 P07 | 17 min | 2 tasks | 33 files |
| Phase 01 P23 | 6 min | 2 tasks | 2 files |
| Phase 01 P08 | 9 min | 3 tasks | 8 files |
| Phase 01 P10 | 11 min | 2 tasks | 8 files |
| Phase 01 P11 | 7 min | 2 tasks | 5 files |
| Phase 01 P12 | not captured | 2 tasks | 4 files |
| Phase 01 P15 | 35 min | 2 tasks | 8 files |
| Phase 01 P09 | 6 min | 2 tasks | 7 files |
| Phase 01 P13 | 6 min | 2 tasks | 7 files |
| Phase 01 P14 | 20min | 3 tasks | 8 files |
| Phase 01 P16 | not captured | 3 tasks | 8 files |
| Phase 01 P17 | 12 min | 1 tasks | 6 files |
| Phase 01 P24 | 12 min | 2 tasks | 13 files |
| Phase 01 P18 | 40min | 3 tasks | 12 files |
| Phase 01 P19 | 30min | 2 tasks | 18 files |
| Phase 01 P20 | not captured | 2 tasks | 7 files |
| Phase 02 P01 | 70 min | 2 tasks | 28 files |
| Phase 02 P14 | 15 min | 2 tasks | 140 files |
| Phase 02 P15 | 5 min | 2 tasks | 14 files |
| Phase 02 P02 | 6 min | 2 tasks | 26 files |
| Phase 02 P16 | 4 min | 2 tasks | 17 files |
| Phase 02 P03 | 17 min | 3 tasks | 51 files |
| Phase 02 P04 | 16 min | 3 tasks | 16 files |
| Phase 02 P05 | 8 min | 3 tasks | 18 files |
| Phase 02 P06 | 12 min | 2 tasks | 7 files |
| Phase 02 P07 | 45 min | 3 tasks | 16 files |
| Phase 02 P08 | 60 min | 3 tasks | 10 files |
| Phase 02 P09 | 5 min | 2 tasks | 11 files |
| Phase 02 P10 | 12 min | 3 tasks | 21 files |
| Phase 02 P11 | 14 min | 3 tasks | 12 files |
| Phase 02 P12 | 13 min | 3 tasks | 15 files |
| Phase 02 P13 | 8 min | 2 tasks | 5 files |
| Phase 03 P01 | 19 min | 4 tasks | 28 files |
| Phase 03 P02 | 20 min | 4 tasks | 29 files |
| Phase 4 P01 | 45 min | 3 tasks | 13 files |
| Phase 4 P02 | 12 min | 3 tasks | 14 files |
| Phase 4 P03 | 45 min | 3 tasks | 14 files |
| Phase 04 P04 | 55 min | 3 tasks | 13 files |
| Phase 4 P05 | 55min | 3 tasks | 20 files |
| Phase 04 P06 | n/a | 3 tasks | 14 files |
| Phase 04 P07 | 14 min | 3 tasks | 14 files |
| Phase 04 P08 | 31 min | 3 tasks | 13 files |
| Phase 04 P09 | 45 min | 3 tasks | 14 files |
| Phase 4 P10 | 40 min | 2 tasks | 11 files |
| Phase 05 P01 | 20min | 3 tasks | 9 files |
| Phase 05 P02 | 20min | 3 tasks | 15 files |
| Phase 05 P03 | 25min | 3 tasks | 8 files |
| Phase 5 P04 | 75min | 3 tasks | 12 files |
| Phase 05 P05 | 90min | 3 tasks | 12 files |
| Phase 05 P08 | 40min | 2 tasks | 6 files |
| Phase 05 P06 | 22min | 3 tasks | 10 files |
| Phase 05 P10 | 25min | 3 tasks | 11 files |
| Phase 05 P11 | 10min | 3 tasks | 12 files |
| Phase 07 P01 | 45min | 3 tasks | 29 files |
| Phase 07 P02 | 40min | 3 tasks | 12 files |
| Phase 07 P03 | 75min | 3 tasks | 20 files |
| Phase 07 P04 | 70min | 2 tasks | 9 files |
| Phase 07 P05 | 55min | 3 tasks | 24 files |
| Phase 07 P06 | not captured | 3 tasks | 29 files |
| Phase 07 P07-07 | multi-session | 3 tasks | 47 files |
| Phase 07 P08 | 3 sessions | 3 tasks | 46 files |
| Phase 07 P09 | 4 sessions | 3 tasks | 29 files |
| Phase 07 P10 | two sessions | 3 tasks | 39 files |
| Phase 07 P11 | n/a | 3 tasks | 31 files |
| Phase 07 P12 | long-running (3 sessions) | 3 tasks | 43 files |
| Phase 07 P13 | 1h | 3 tasks | 26 files |
| Phase 08 P01 | 25min | 1 tasks | 18 files |
| Phase 08 P02 | 30min | 2 tasks | 18 files |
| Phase 08 P03 | 8min | 2 tasks | 6 files |
| Phase 08 P04 | 20min | 1 tasks | 16 files |
| Phase 08 P05 | 15min | 1 tasks | 16 files |
| Phase 08 P06 | 20min | 2 tasks | 13 files |
| Phase 08 P07 | 25min | 1 tasks | 14 files |
| Phase 08 P08 | 35min | 1 tasks | 20 files |
| Phase 08 P09 | 15min | 1 tasks | 8 files |
| Phase 08 P10 | n/a (paused run) | 3 tasks | 17 files |
| Phase 08 P11 | 10min | 1 tasks | 10 files |
| Phase 08 P12 | 25min | 2 tasks | 16 files |
| Phase 08 P13 | 35min | 2 tasks | 12 files |
| Phase 08 P14 | 35m | 1 tasks | 14 files |
| Phase 08 P15 | 75min | 3 tasks | 10 files |
| Phase 08 P16 | 20min | 2 tasks | 10 files |
| Phase 08 P17 | 20min | 1 tasks | 10 files |
| Phase 09 P01 | 14min | 2 tasks | 16 files |
| Phase 09 P02 | 25min | 3 tasks | 10 files |
| Phase 09 P03 | 14min | 3 tasks | 25 files |
| Phase 09 P04 | 19min | 2 tasks | 7 files |
| Phase 09 P05 | 42min | 3 tasks | 4 files |
| Phase 09 P06 | 12min | 2 tasks | 3 files |
| Phase 09 P07 | 12min | 2 tasks | 4 files |
| Phase 09 P08 | 15min | 3 tasks | 6 files |
| Phase 09 P09 | 10min | 2 tasks | 11 files |
| Phase 09 P10 | 6min | 2 tasks | 11 files |
| Phase 09 P11 | 45min | 2 tasks | 159 files |
| Phase 09 P12 | 50min | 3 tasks | 2 files |
