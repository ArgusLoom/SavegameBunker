# Phase 1 — Shared conventions for every plan

Every PLAN.md of this phase references this file. It fixes the formats that several plans write or
check, so parallel plans agree without reading each other. Where a plan says "per CONVENTIONS §N",
this file is the contract. Everything written to disk is English.

## 1. Locked inputs

- `.planning/WIKI-SCHEMA.md` (OD9) fixes wiki layout, frontmatter, page types, ingest order and lint
  rules. It is deleted only by plan 01-21, after `CLAUDE.md` "The Wiki" and `docs/wiki/about.md`
  carry its rules (plan 01-06).
- User decisions of 2026-12-08:
  - **UD-1** Accepted decision IDs are OD1, OD8, OD12, OD13, OD15, OD17, OD20, held in ONE constant:
    `scripts/test-vocabulary.psd1` key `AcceptedDecisionIds`. Both `scripts/lint-wiki.ps1` and
    `scripts/check-test-skips.ps1` read it with `Import-PowerShellDataFile`; neither repeats the list.
  - **UD-2** The OneDrive placeholder generator is a capability probe that always returns a
    `platform:` reason (Cloud Files placeholder creation unproven; `CfCreatePlaceholders` returned
    0x8007017C in research). No Cloud Files API call. Gap recorded in `.planning/WISHLIST.md`.
  - **UD-3** The locked-file and writer-open generators exist with self-tests; no acceptance test that
    depends on writer-open behaviour is ported (v1 opens sources with `FileShare.Read`, no decision
    covers the change). The gap is listed in the wiki.
  - **UD-4** `behaviors/unmapped-v1-tests.md` may use `Class.*` rows with an expected method count and
    one shared reason; the lint checks each count against the v1.0.2 extractor.
  - Pending-skip allowance for Phase 1 is 0: `scripts/skip-allowance.json` is
    `{ "pendingAllowedSlices": [] }`.

## 2. v1 test inventory (source of truth for coverage)

`scripts/inventory-v1-tests.ps1` reads `tests/SavegameBunker.Tests/*.cs` at tag `v1.0.2` with
`git ls-tree` and `git show` and prints one `Class.Method` key per `[Fact]`/`[Theory]` method,
sorted ordinal, distinct. **Class rule:** only a `class` declaration that starts in column 0
(`^(public |internal |private )?(sealed |static |abstract )*(partial )?class\s+(\w+)`) sets the
current class. The research snippet's `^\s*...class` rule is wrong: it attributes 19 tests to the nested
helper `SynchronousProgress` (BackupServiceTests), 12 to `ByteProgressRecorder`, 9 to
`FakeRowActionHost`, 6 to `ThrowingConfirmDialogService`. The column-0 rule was executed during
planning and reproduces the TRX `className` set exactly: **676 keys in 46 classes**.

Class ownership (every class has exactly one owning plan, which ports or lists every method):

| Plan | Classes |
|------|---------|
| 01-08 | PathResolverTests (26), IdSlugTests (7), PathCompareTests (3), SizeFormatTests (1) |
| 01-09 | GameCatalogTests (31) |
| 01-10 / 01-13 | BackupServiceTests (79): 01-10 handles declarations at lines 78-756, 01-13 lines 757-1626 and sets the class ingested |
| 01-11 | KnownGamesScannerTests (22) |
| 01-14 | RestoreServiceTests (37) |
| 01-15 | BackupComparerTests (18), SaveStatusScannerTests (14), BulkRunRulesTests (10) |
| 01-16 | the 34 remaining classes (12 leaf helpers, 22 view-model and coordinator classes) |
| 01-20 | ServiceContractTests (3) |

## 3. Acceptance suite rules

- Projects: `tests/SavegameBunker.Acceptance` (net10.0, `OutputType Exe`, no project reference at
  all) and `tests/SavegameBunker.Acceptance.V1` (net10.0-windows, `UseWPF`, `OutputType Exe`,
  references the v1 app and the Acceptance project). Packages, both projects, exactly:
  `xunit.v3.mtp-off` 4.0.4, `xunit.runner.visualstudio` 4.0.2, `Microsoft.NET.Test.Sdk` 18.12.0.
- Namespaces: `SavegameBunker.Acceptance.Driver`, `.Contracts`, `.World`, `.Layouts`,
  `.LayoutSelfTests`, `.FixtureIntegrity`, `.Infrastructure`; V1 project root namespace
  `SavegameBunker.Acceptance.V1`. A namespace segment never equals a type name in it.
- Contract classes: `public abstract class <Name>Contract : AcceptanceContract` in
  `tests/SavegameBunker.Acceptance/Contracts/<Name>Contract.cs`. Exactly one concrete subclass
  `public sealed class <Name>Contract_V1 : <Name>Contract` in
  `tests/SavegameBunker.Acceptance.V1/<Name>Contract_V1.cs` overriding `CreateDriver()` with
  `new V1Driver()` and `IsLegacy` with `true`.
- Every test method in `Contracts/` carries `[Trait("Behavior", "BHV-<AREA>-<NNN>")]` and
  `[Trait("Slice", "<Paths|Catalog|Backup|Status|Scan|Restore>")]` on the method itself. A test
  changed by a decision additionally carries one `[Trait("Decision", "OD<n>")]` per decision, from
  the UD-1 list only, asserts the **v2 expectation** through the driver, and is skipped on V1 by
  `AcceptanceContract.InitializeAsync` (never by hand).
- Tests reach the engine only through `IEngineDriver` slice members. Read-only inspection of the
  filesystem and of ZIP entry names with BCL APIs is allowed (`World/ArchiveInspector.cs`); a test
  never extracts an archive.
- Assertions are set-based: no ZIP entry order, compression level, archive byte size, ZIP entry
  time or `-N` collision number. The one exception is the user-visible promise that each entry keeps
  its source file's last-write time (BackupServiceTests line 1063); it compares with the 2-second
  precision of ZIP DOS times. Distinct archive timestamps come from
  `await driver.NextBackupMomentAsync()`, never from a sleep in a test.
- An unavailable capability is `if (Capabilities.X(...) is { } why) Assert.Skip(why);`. A ported test
  never returns early on a failed probe.
- A ported assertion is never weakened to pass on `V1Driver`. A v1 test that fails through the driver
  is a driver mapping defect (fix the driver) or a decision-changed test (tag it); anything else
  stops the plan and is reported.
- Code style: `sealed` unless abstract, file-scoped namespaces, `Nullable` enabled, XML doc
  comments on public types saying why, warning-free at default analysis level, pass
  `TestContext.Current.CancellationToken` where xUnit1051 asks.

## 4. Skip-reason vocabulary (closed)

| Prefix | Exact form | Produced by |
|--------|------------|-------------|
| `pending:` | `pending: slice=<Slice> op=<Operation>` | V2Driver from Phase 2; never in Phase 1 |
| `decision:` | `decision:OD<a>` or `decision:OD<a>,OD<b>` with IDs sorted by numeric value, no spaces | `AcceptanceContract.InitializeAsync` through `DecisionSkipReason.For` |
| `platform:` | `platform: <capability> <detail>` | `Capabilities` probes only |

## 5. Decision-changed v1 tests (candidates; the porting plan confirms each by reading its body)

| Decision | Candidate v1 tests (line of declaration at `v1.0.2`) |
|----------|-------------------------------------------------------|
| OD1 overlap refused | BackupServiceTests 777, 802, 832, 864, 1289-1610 block; RestoreServiceTests 236, 803, 823, 849, 877, 903, 925. `Backup_accepts_a_destination_on_the_save_data_own_volume` (137) is NOT changed (volume rule untouched) |
| OD8 skip if unchanged | BackupServiceTests 372, 570, 1240, 1263; RestoreServiceTests 357. Port backup-twice tests with `new BackupRequest(AllowReuse: false)` so they stay decision-free, and add one new OD8-tagged test for the default skip (plan 01-10) |
| OD12 manifest path | Exact-entry-set assertions (BackupServiceTests 185, 1063; RestoreServiceTests 77) become "game files present at the archive root, `.savegamebunker/` ignored" and stay decision-free; tag only a test that pins the absence of extra entries |
| OD13 ask first | RestoreServiceTests 177, 209, 128, 257, 104, 679, 696 |
| OD15 no `-pre-restore` | RestoreServiceTests 128, 357; BackupServiceTests 757 |
| OD17 v1 defects | No v1 test; plan 01-14 writes two new tagged tests (only files in an unreadable subfolder is not "nothing to protect", restore stops before the swap; save folder that is a junction is swapped at its target, link untouched) |
| OD20 readability probe first | RestoreServiceTests 104 |

A test changed by two decisions carries both traits; its wiki entry has a **Replaced v1 behaviour**
line naming both.

## 6. Wiki formats

- Behaviour entry with a test (index entry):
  `### BHV-<AREA>-<NNN> — <title>` then bullets `- **Test:** \`<Contract>.<Method>\` (acceptance suite)`,
  `- **Ported from:** \`<V1Class>.<Method>@v1.0.2\`` (several keys comma-separated when one contract
  test replaces several v1 tests), optional `- **Replaced v1 behaviour:** <what v1 did> (<decision IDs>)`,
  `- **Why it matters:** <relative link to an invariant or SPEC section>`.
- Prose block (no engine test can hold it): `### BHV-UI-<NNN> — <title>` with bullets **Given**,
  **When**, **Then**, **Evidence** (UAT item, SPEC section or `path#Lx-Ly@v1.0.2`), **v2 coverage**
  (`UI acceptance script` | `view-model test` | `deferred (<reason>, <date>)`).
- Area prefixes and owners: PATHS, IDS (tracer BHV-PATHS-001: test 01-01, wiki entry 01-22; the
  rest 01-08), CATALOG (01-09), BACKUP (01-10 numbers
  from 001; 01-13 runs in parallel with nothing else in BACKUP and numbers from 101 so the two never
  collide), SCAN (01-11), UI (01-12), RESTORE (01-14), STATUS (01-15), ROBUST (01-20). IDs are never
  reused.
- Concept pages and their writers (link targets other plans may name in "Knowledge now in"):
  `concepts/layout-generators.md` (01-03), `concepts/fixture-corpus.md` (01-07),
  `concepts/archive-naming.md`, `concepts/archive-layout.md`, `concepts/reparse-points.md`,
  `concepts/known-folders.md`, `concepts/threading-and-progress.md`,
  `concepts/wall-clock-comparison.md` (01-24), `concepts/v1-driver-mapping.md` (01-20). A link to a
  page of a parallel plan resolves only after the merge; put it in a returns row, not in a page.
- `behaviors/unmapped-v1-tests.md`: one `## <Class>` section per class (46), a line
  `Status: pending` or `Status: ingested`, then a table `| Test | Count | Reason | Knowledge now in |`.
  `Test` is `` `Class.Method` `` or `` `Class.*` `` (Count required, equals the class's method count, and
  the class then has no other row and no Ported-from key). Reason starts with one of `impl-detail:`,
  `leaf-copy`, `vm-structure`, `duplicate:`. `Knowledge now in` holds a resolving relative link or a
  BHV ID; `leaf-copy` rows may hold `Phase 2 leaf copy (ARCH-07)`.
- `behaviors/feature-inventory.md` (type `index`): table
  `| ID | Function | Where in v1 | Behaviour page | Status |`, IDs `FI-<NNN>`, Behaviour page a
  resolving relative link, Status `active` or `deferred (2026-12-07)`. High Contrast, screen-reader
  support and Alt access keys are `deferred (2026-12-07)`.
- `behaviors/ui-acceptance-script.md` (type `page`): items `### UIA-<NNN> — <function>` with bullets
  **Covers** (FI IDs), **Precondition**, **Steps** (numbered, named by function, never by control
  position), **Expected** (v1 strings as starting expectation).
- Sources entries: `<repo path>[#Lx-Ly]@v1.0.2`, a commit hash (7-40 hex, optional subject), a
  repository document (`SPEC.md#anchor`, `docs/...`), a `.planning/...` path (historical source only)
  or a relative link to a `sources/` page.

## 7. Wiki returns and the batch merger

Parallel plans never write `docs/wiki/index.md`, `docs/wiki/log.md`,
`docs/wiki/behaviors/unmapped-v1-tests.md` or the `verified_by` lists of `docs/wiki/invariants/*.md`.
Instead each writes `.planning/phases/01-knowledge-capture/returns/01-<NN>-returns.md` with four
sections, each possibly empty:

- `## Index lines` — bullets `- <folder>: <the exact line for index.md>`.
- `## Log lines` — complete log entries in log.md format, `## [YYYY-MM-DD] <op> | <subject>` plus body.
- `## Unmapped rows` — per class `### <Class> — set ingested` or `### <Class> — keep pending`, then the
  table rows exactly as they go into the class section.
- `## Invariant links` — bullets `- invariants/<page>.md: BHV-…, BHV-…`.

Mergers (the wave in brackets is the producers' wave; each merger runs one wave later): 01-08
applies the returns of 01-03 to 01-07 (wave 3), 01-17 those of 01-10, 01-11, 01-12 and 01-15
(wave 4), 01-18 those of 01-09, 01-13, 01-14, 01-16 and 01-24 (wave 5), 01-21 those of 01-19 and
01-20 (wave 6). Plan 01-22 creates index.md and log.md alone in wave 2 and writes them directly. A
merger indexes and logs its own pages directly and runs the lint without `-AllowUnindexed`; every
other plan runs it with `-AllowUnindexed`. Pages a plan commits are present on the main line after
its wave merges; only their index, log, unmapped and `verified_by` lines wait for the merger.

Every producer writes its returns file, even with all four sections empty. Every merger's merge
task verifies with `.planning/phases/01-knowledge-capture/check-returns-merged.ps1 -Merger <own id>`
(created by plan 01-08) before the lint. It exits 1 when a returns file of one of that merger's
producers is missing, when any of its lines is not applied verbatim (Index line in index.md, log
heading in log.md, Unmapped row inside its class section, `set ingested` without
`Status: ingested`, Invariant link ID absent from that invariant's frontmatter), or when a returns
file belongs to no merger. The map above is held once more in that script; change both together.

## 8. Commands

- Lint: `pwsh -NoProfile -File scripts/lint-wiki.ps1 [-AllowUnindexed] [-ExitGate auto|on|off]`,
  summary line `Wiki lint: <n> error(s), <m> warning(s).`, exit 1 on any error.
- Skip gate: `pwsh -NoProfile -File scripts/check-test-skips.ps1 -ResultsDir <dir> -AllowanceFile scripts/skip-allowance.json`,
  summary line starting `Skip gate:`, exit 1 on any violation.
- Script self-tests: `pwsh -NoProfile -File scripts/test-scripts.ps1`.
- Returns merge check (mergers only): `pwsh -NoProfile -File .planning/phases/01-knowledge-capture/check-returns-merged.ps1 -Merger <01-08|01-17|01-18|01-21>`,
  summary line `Returns merge check (<merger>): <f> file(s), <n> line(s) checked, <u> unmerged.`, exit 1 on any finding.
- Slice run: `dotnet test tests/SavegameBunker.Acceptance.V1 -c Release --filter "FullyQualifiedName~<Contract>_V1" --logger "trx;LogFileName=<slice>.trx" --results-directory TestResults/<slice>`
  (VSTest prints "No test matches the given testcase filter" and exits 0 when the filter is wrong:
  treat that text as failure).
