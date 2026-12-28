# Phase 9: Cutover - Research

**Researched:** 2026-12-28
**Domain:** Release engineering (.NET 10 single-file publish, GitHub Actions), v1 removal, documentation, license notices, merge mechanics
**Confidence:** HIGH for the repository inventory and the build experiments; MEDIUM for license obligations; LOW for runner behaviour that was not run

## Summary

The v1 removal is small. A trial on a scratch clone (delete `legacy/` and `Acceptance.V1`, remove both from the solution, name the v2 exe `SavegameBunker`) left exactly **five failing tests**, all of them legacy-only facts. Wiki lint stayed at 0 errors. The baseline on a clean clone is green: 3774 results, 3713 passed, 61 skipped, 0 failed. [VERIFIED: scratch clone at 5444781, `dotnet test` + `check-test-skips.ps1`]

The release work is larger than "repoint the workflow". The v2 project lacks the exe name, manifest, publish properties and documentation suppression that v1 has. Renaming the assembly breaks four pack URIs. The v2 zip must **not** contain `games.json`, because v1's zip does, and v2's would overwrite an upgrading user's catalog. The exe is byte-identical across checkout folders, but not across line endings and not across Windows and Linux hosts. So `eol=lf` is needed, and the claim holds for one environment only.

Three findings were not in the context and need an owner ruling: (1) after a downgrade, a v1 backup made after v1 restored a v2 archive is **refused** by v2 (reproduced); (2) the Windows .NET binaries inside the exe are under the .NET Library License and the Windows SDK license, not only MIT; (3) 10 branch-only commit hashes in wiki `sources:` will fail wiki lint if the history is rewritten and the old branch is deleted.

**Primary recommendation:** Order the plans: publish properties and release workflow, then documentation, then the `legacy/` deletion as the last code commit, then a branch dry run of the release, then the blocking owner checkpoint (history split, merge, tag).

<user_constraints>
## User Constraints (from CONTEXT.md)

### Locked Decisions

**D-01 No tag on the old tip of `dev/refactoring`**
- The branch tip gets no archive tag before the merge (owner, 2026-12-28).
- Consequence to plan for: `docs/wiki/`, `tests/SavegameBunker.Acceptance/Fixtures/README.md` and the
  planning files cite hashes that exist only on this branch. Nothing may rely on a tag to resolve them.

**D-02 No squash and no merge before the owner's OK; not everything in one commit**
- The plan stops at a blocking owner checkpoint before any squash, history rewrite or merge to `main`.
- The history must not land in `main` as one single commit. The owner's preference is one commit per phase.
- The exact split is decided together with the owner at that checkpoint, not in the plan. The plan prepares
  the options and their trade-offs (phases overlap in time) and performs none of them beforehand.

**D-03 OneDrive is a named limit, not a release blocker**
- v2.0.0 ships without the checks against a real OneDrive client (04-UAT test 3, 07-UAT cases 7 and 9). The
  owner's PC has no OneDrive client.
- SPEC.md and README say that save folders with online-only OneDrive files were not checked with a real
  client.

**Carried forward (decided earlier, not reopened)**
- `legacy/`, `V1Driver` and `Acceptance.V1` are deleted with every dependent as the cutover's last code
  commit (owner, 2026-12-12; ROADMAP Phase 9 criterion 4).
- The download carries the license notices named in ROADMAP Phase 9 criterion 5 (owner, 2026-12-28).
- Pushes to `main`, force pushes and tags are never made without the owner. The tag `v2.0.0` triggers
  `release.yml`, so it is an owner step as well.
- No new guard, lint or gate (tooling freeze, ROADMAP). Existing tooling is kept working.

### Claude's Discretion
- Plan split, wording of the documentation, and how the release workflow packs help and notices.

### Deferred Ideas (OUT OF SCOPE)
- Real OneDrive check (see D-03), when a machine with a client is available.
</user_constraints>

<phase_requirements>
## Phase Requirements

| ID | Description | Research Support |
|----|-------------|------------------|
| REL-01 | SPEC, DECISIONS, CLAUDE.md, README, user guide (en, de), CHANGELOG describe v2 with the known limits and the `%LOCALAPPDATA%` note | Documentation gap table, known-limits table |
| REL-02 | Deterministic release build; claim reads "rebuild on the same CI image" | Determinism findings, `eol=lf`, SDK pin question |
| REL-03 | v1.0.x stays downloadable; v2.0.0 notes say how to go back and what is lost | Downgrade facts; release-note extraction rule |
| REL-04 | Suite green with zero pending, UI script passes, wiki lint passes, `legacy/` gone, released and merged | Deletion inventory, milestone criteria table, merge mechanics |
</phase_requirements>

## Project Constraints (from CLAUDE.md)

- Everything written to disk is English.
- Exactly two shipped `PackageReference`s (WPF-UI 4.3.0, CommunityToolkit.Mvvm 8.4.2). No third. Trimming off. No new package is needed in this phase.
- A behaviour change updates its test and its `BHV` wiki entry in the same commit. Run `pwsh -NoProfile -File scripts/lint-wiki.ps1` before committing wiki or test changes.
- A v1 test is never deleted without being ported or listed in `docs/wiki/behaviors/unmapped-v1-tests.md`. The `Acceptance.V1` tests are adapters, and lint passes without them.
- `SPEC.md` is the public specification; `docs/DECISIONS.md` changes alongside. Code, tests and shipped docs never depend on `.planning/`.
- Surgical changes, minimum code, no speculative features.
- The app does not touch the registry. Forward slashes stay valid in catalog paths. An absent and a malformed catalog stay different.
- Memory notes that apply: start the real app before any hand-off; push of working branches is allowed, `main`, force and tags are not; reply in German, files in English.

## Architectural Responsibility Map

| Capability | Primary tier | Secondary | Rationale |
|------------|-------------|-----------|-----------|
| Exe name, manifest, self-contained single file | `src/SavegameBunker.App.csproj` | - | Build property of the shipped project |
| Deterministic bytes | `.gitattributes`, `src/Directory.Build.props` | release workflow | Source bytes and compiler settings |
| Help, notices, zip, checksum | `release.yml` | `docs/userguide/` | Packaging only; the app only reads `help/` |
| v1 removal | solution, tests, workflows | docs | No `src/` code references `legacy/` |
| Merge and tag | owner | - | Locked: never without the owner |

## Deletion inventory (question 1)

### Delete

| Item | Note |
|------|------|
| `legacy/` (all: app, `FixtureGen`, `CLAUDE.md`, `Directory.Build.props`) | 84 tracked files |
| `tests/SavegameBunker.Acceptance.V1/` | 19 tracked files; only referencer of `legacy/` (`.csproj` line 20) |
| `SavegameBunker.sln` entries for both projects and the `legacy` solution folder | `dotnet sln remove` cleared all of them in the trial |
| `tests/.editorconfig` sections for `SavegameBunker.Acceptance.V1/*` (from line 41) | Dead globs |
| `ResourceKeyTests.Copied_resource_files_are_byte_identical_to_their_legacy_originals` (+ XML comment "Remove this fact when legacy/ is deleted", lines 81-97) | Failed in trial (3 cases) |
| `StrictnessTests.Legacy_v1_evaluates_non_strict` (line 37) | Failed in trial |
| `KnownGamesCatalogTests.The_embedded_table_is_byte_identical_to_the_reviewed_legacy_file` (line 279) | Failed in trial |
| `RepoPaths.Legacy` (`RepoPaths.cs`) | No user after the three deletions and the `ProjectReferenceTests` edit |
| `-MinV1Results 1` in `test.yml` line 85 | Named by ROADMAP criterion 4 |

No deleted test carries a `Behavior` trait that a wiki `Test` line names, and lint passed after the trial. [VERIFIED: trial]

### Repoint or edit

| File | Change |
|------|--------|
| `release.yml` line 57 (cache key), line 80 (`csproj_version` grep), line 104 (publish project) | Point at `src/SavegameBunker.App/SavegameBunker.App.csproj` |
| `test.yml` lines 55, 106 (`'legacy/**/*.csproj'` in cache key), lines 1-20 header comment, "V1 suite" comment above `test-linux` | Remove legacy/V1 wording |
| `tests/SavegameBunker.Core.Tests/Architecture/CiWorkflowTests.cs` | Line 83 asserts `-MinV1Results 1`; rename `The_windows_gate_requires_at_least_one_v1_and_one_v2_result`; line 107 names `Acceptance.V1` |
| `ProjectReferenceTests.cs` | Drop `V1AdapterProject` (line 12) and its branch; keep "no v2 project references `legacy/`" or delete the class. It passed in the trial only because the V1 theory row vanished |
| `Root_props_stay_free_of_strictness` comment, `tests/Directory.Build.props`, `src/Directory.Build.props`, `.editorconfig` headers | Comments that explain things by `legacy/` |
| `CLAUDE.md` | Commands, two-apps paragraph, `legacy/` notes, catalog-file rule, v1 architecture section, CI text ("V1 suite") |
| `README.md` lines 178, 204 | `dotnet run` and `publish` commands |
| `tests/SavegameBunker.Acceptance/Fixtures/README.md` | Generator path and branch-only hash `97be3a6`; state that the generator was removed with v1. README is excluded from `fixtures.sha256` |
| `docs/wiki/concepts/fixture-corpus.md` (line 56), `concepts/v1-driver-mapping.md`, `about.md` (source-of-truth list: "in `legacy/` until the end of phase 5") | Past tense. History pages stay (`applies_to: v1`) per `about.md` |
| `docs/DECISIONS.md` | Entry for the cutover |

### Keep

| Item | Why |
|------|-----|
| `scripts/inventory-v1-tests.ps1`, `lint-wiki.ps1`, all `@v1.0.2` citations | Read the tag, not the folder |
| `scripts/check-test-skips.ps1`, its `-MinV1Results` parameter and fixtures | Parameter defaults to 0; removing it changes tooling and self-test fixtures (freeze). Only the CI flag goes |
| `scripts/test-vocabulary.psd1`, `Decision` traits (19 lines), `_V2` suffix, `ContractCompleteness` | Still linted and used |
| `AcceptanceContract.IsLegacy` and `DecisionSkipReason` | Becomes dead code (8 subclasses return `false`). Recommend leaving it and naming it, or deleting all of it in the deletion commit. Planner's choice |
| `.gitattributes` fixture rule | Must stay the last matching rule |

### Resources shared with legacy

v2 has its own copies of `app.ico`, `titlebar-icon.png`, `empty-state-icon.png`, `Icons/SavegameBunkerIcons.xaml` and `Core/KnownGames/known-games.json`. No `.csproj` in `src/` links into `legacy/`. After deletion the v2 files are the sources. [VERIFIED: `git ls-files`, csproj files]

**Missing in v2:** `app.manifest` (copy from `legacy/SavegameBunker/app.manifest` before deletion).

**Fixture corpus without FixtureGen:** nothing is needed. The corpus is static, checksummed (`fixtures.sha256`), and the README says "Do not regenerate". `Core.Tests` links `archives/v1/plain.zip`; keep it. [VERIFIED: Fixtures/README.md:1-7, Core.Tests.csproj:33-34]

`docs/screenshot.png` is a v1.0.2 capture and is used by README and both guides. It must be retaken.

## games.json (question 2)

- v2 ships **no** file beside the exe. `CatalogService.DefaultCatalogPath` is `games.json` in the exe folder; an absent file is seeded from `CatalogFile.SeedTemplate` (`CatalogFile.cs:258`). The template is longer than v1's `games.json` (it adds the `.bak` sentence). [VERIFIED: CatalogService.cs:21,53-54; diff]
- v1's publish output contains `games.json` next to the exe (verified by publishing v1: `SavegameBunker.exe`, `games.json`). The release zips it.
- **Therefore: do not add `games.json` to the v2 publish.** An upgrading user who unzips v2 over the v1 folder then keeps the catalog. This satisfies "a user upgrading from 1.0.x needs to do nothing".
- Say in the release notes: unzip over the old folder, or copy `games.json` to the new folder.
- CLAUDE.md "One catalog file" rule must become: no catalog ships; the app seeds one.

## Publish gap (question 3)

| Item | v1 csproj | v2 csproj today | Action |
|------|-----------|-----------------|--------|
| `AssemblyName` | `SavegameBunker` | none, exe is `SavegameBunker.App.exe` | Set `SavegameBunker`; change `SavegameBunker.App;component` in `Infrastructure/ThemeTokens.cs:19`, `Views/AboutView.xaml:33`, `Views/MainWindow.xaml:237,337`, `App.Tests/Views/ThemeSwitchTests.cs:76`. Trial: all App tests passed with this |
| `ApplicationManifest` | `app.manifest` (`asInvoker`, `supportedOS` Win10/11) | SDK default (`MyApplication.app`, no `supportedOS`) | Copy the manifest |
| `SelfContained`, `RuntimeIdentifier=win-x64`, `IncludeNativeLibrariesForSelfExtract` | conditional on `PublishSingleFile` | missing | Copy the conditional block |
| Single file, compression | command line | command line works | Keep on command line |
| `DebugType=none`, `DebugSymbols=false` | command line | command line works | Keep (Core needs it too) |
| Documentation XML | `PublishDocumentationFile=false` | publish emits `SavegameBunker.App.xml` and `SavegameBunker.Core.xml` | `PublishDocumentationFiles=false` (plural) removed both in a trial |
| `Version` | 1.0.2 | 2.0.0 | Already set |
| Icon, `BuildDate` | yes | yes | Nothing |
| `help/` | built by workflow | `HelpPath.Resolve` already reads `help/<en\|de>/index.html` | Workflow only |

[VERIFIED: both csproj files; publish runs on 2026-12-28]

**Exe contents:** the published output is one file of about 68 MB; no satellite folders or native DLLs beside it (WPF's localized satellites are bundled). Trimming stays off. [VERIFIED: publish listing] The published v2 exe was **not started** in this research; add a smoke step (start on an empty folder and on a real catalog, switch theme, open About and the guide). [ASSUMED] that pack URIs and WPF-UI dictionaries load from the single file as they do in `dotnet run`.

## Determinism (question 4)

Publish experiments (flags of `release.yml`, `BuildDate` fixed):

| Comparison | Result |
|------------|--------|
| Same commit, two clones in folders of different length, CRLF checkout | **Identical** SHA-256 |
| `GITHUB_ACTIONS` set vs unset (same folder, incremental) | Identical |
| CRLF checkout vs LF checkout, same machine | **Different** |
| Windows host (SDK 10.0.405) vs Linux container (SDK 10.0.404) | **Different**; two variables, not separated |

- `Deterministic` already evaluates to `true`; `ContinuousIntegrationBuild` is `true` only under `GITHUB_ACTIONS` and already set in `src/Directory.Build.props`. SourceLink is on by default, so the commit hash is part of the exe. [VERIFIED: `dotnet msbuild -getProperty`]
- `.gitattributes` has `* text=auto` and no `eol`; Windows working trees are CRLF (1348 files `i/lf w/crlf`). Raw string literals such as `SeedTemplate` take their line endings from the source file. Change to `* text=auto eol=lf`, keep `*.sln text eol=crlf` below it, keep the fixtures `-text` rule last. The index is already LF, so no content changes; local checkouts need a refresh. [VERIFIED: `git ls-files --eol`; the cause of the difference is ASSUMED to be the raw literals]
- `BuildDate` comes from the CHANGELOG date, so it is stable.
- **SDK drift:** `global.json` pins `10.0.400` with `rollForward: latestFeature`. `setup-dotnet` then installs the newest matching SDK at run time, and a self-contained publish takes the runtime pack of that SDK. The SDK is not part of the runner image. [CITED: github.com/actions/setup-dotnet README; runtime-pack selection ASSUMED] `runs-on: ubuntu-latest` also moves.
- Recommendation: pin `runs-on: ubuntu-24.04` in the release job and write SDK version, `$ImageOS`/`$ImageVersion` [ASSUMED variable names] into the job summary and release notes. No gate.
- **Zip:** today's `zip -r` is not reproducible (two runs with touched files gave different hashes). This gave identical hashes in the SDK container:
  ```bash
  epoch="$(git log -1 --format=%ct)"
  (cd publish && find . -exec touch -h -d "@$epoch" {} + && find . -type f | LC_ALL=C sort | TZ=UTC zip -X -D -q "../$zip" -@)
  ```
- **Help:** two Zensical 0.1.1 builds gave identical trees (no dates, no `lastmod`). Its dependencies are unpinned (`markdown`, `pygments`, `pymdown-extensions`, `jinja2`, `zensical-ui`, ...), so a later rebuild may differ. **Claim byte identity for the exe only.** [VERIFIED: diff of two builds, `pip freeze`]
- `release.yml` line 98 `dotnet build SavegameBunker.sln -c Release` succeeds on Linux with v2 (0 warnings). [VERIFIED: container]
- The release job restores NuGet and pip caches. Removing both caches from the release job costs little and removes a source of difference and of poisoning.

## License notices (question 5)

| Component in the exe | Files in the restored package | License |
|----------------------|------------------------------|---------|
| WPF-UI 4.3.0 | `LICENSE.md`, `ThirdPartyNotices.txt` (7031 bytes) | MIT |
| WPF-UI.Abstractions 4.3.0 (**transitive, also shipped**) | `LICENSE.md`, `ThirdPartyNotices.txt` | MIT |
| CommunityToolkit.Mvvm 8.4.2 | `License.md`, `ThirdPartyNotices.txt` (8600 bytes) | MIT |
| `microsoft.netcore.app.runtime.win-x64` | `LICENSE.TXT`, `THIRD-PARTY-NOTICES.TXT` (83 KB) | MIT text in the package |
| `microsoft.windowsdesktop.app.runtime.win-x64` | `LICENSE` only | MIT text in the package |

[VERIFIED: `~/.nuget/packages`]

- Microsoft's product statement differs from the package text: **on Windows the binary distribution is under the .NET Library License**, including `coreclr.dll` in single-file apps, `PresentationNative_cor3.dll`, `wpfgfx_cor3.dll`, `vcruntime140_cor3.dll`; `D3DCompiler_47_cor3.dll` is under the Windows SDK license. [CITED: github.com/dotnet/core license-information.md and license-information-windows.md]
- The .NET Library License allows redistribution as part of an application. It asks to require distributors and users to agree to terms that protect the code at least as much, and to indemnify Microsoft. [CITED: dotnet.microsoft.com/en-us/dotnet_library_license.htm] Whether a short notice satisfies this is a legal judgement; see Open Questions.
- `dotnet/wpf` has its own `THIRD-PARTY-NOTICES.TXT` (zlib, Json.NET), which the WindowsDesktop package does not carry. [CITED: raw.githubusercontent.com/dotnet/wpf/main/THIRD-PARTY-NOTICES.TXT]
- WPF-UI's notices name the Segoe Fluent Icons font with a restrictive text. `Wpf.Ui.dll` embeds only `fluentsystemicons-filled.ttf` and `-regular.ttf`, not Segoe. Copy the notices file unchanged. [VERIFIED: resource listing]

**Where:** zip root: `LICENSE.txt` (this project, not in the v1 zip), `THIRD-PARTY-NOTICES.txt`. Assemble the second file in `release.yml` by concatenating the files above from the package folders that the publish restored, with one header per component. A committed copy would go stale when the SDK moves. Add a short hand-written header naming the Microsoft license terms with links. Commit the wpf notices text or fetch nothing at build time.

## Documentation gap (question 6)

| File | Size now | Still v1 | Work |
|------|---------|----------|------|
| `SPEC.md` | 731 lines, 64 KB, 290 lines are `>` v2.0 overlays | "Scope (v1)", "UI (v1, minimal)", "UI shows ... Backup/Restore per row", restore and status rules of v1 with v2 blocks beside them, stale limits | Largest item. Fold the overlays into the main text and drop v1-only statements. Suggest 2 plans: data model + features; UI, errors, known limits |
| `docs/DECISIONS.md` | 125 lines, 30 KB | 39 rows say "owner to confirm" | Add cutover entries (reproducibility, notices, v1 removed). Small, unless the owner wants the 39 rows settled |
| `CLAUDE.md` | 200 lines, 13 KB | see deletion table | Medium |
| `README.md` | 211 lines, 10 KB | Status words, restore order ("safety copy then ask"), row buttons, Alt keys, `Refresh`, `Help` button, `legacy/` commands, ~63 MB | Near rewrite |
| `docs/userguide/en` (10 pages) | 17 KB | Every task page: Scan, Back up all changed, row buttons, Alt shortcuts, Backup folder button, theme | Rewrite; 1 plan |
| `docs/userguide/de` (10 pages) | 22 KB | Same | Rewrite from the English pages; 1 plan |
| `zensical.toml` (2) | 103 lines each | nav titles such as Scan [ASSUMED, check] | Small |
| `CHANGELOG.md` | 146 lines | no `[2.0.0]` section | One section with `###` subsections only (the release-note `awk` stops at the next `## [`), including "Going back to 1.0.2" |
| `docs/screenshot.png` | v1.0.2 window | yes | Retake from v2 with invented games and no personal path |
| `SECURITY.md`, `docs/userguide/README.md` | small | current enough | none |

Guide wording must use the texts of `Properties/Strings.resx`, because the guide promises "exactly by the text it carries in the program". Restore order in v1 guide text (safety copy before asking) is wrong for v2 (ask first).

### Known limits

| Limit | In SPEC now | Action |
|-------|-------------|--------|
| Wall-clock comparison (line 676) | stale | Correct: holds only for legacy archives |
| Legacy archives not re-verifiable | yes (line ~700) | Trim |
| FAT32 guard window and two-copy write race (line 721 ff.) | stale | Remove; v2 compares bytes and runs one copy |
| "never a checksum" | not found | done |
| Correct hashes do not make a consistent snapshot | partial (line 673) | Reword |
| No ADS, hard links, attributes, ACLs in an archive | missing | Add |
| Manual restore in Explorer fails beyond 260 characters | missing | Add |
| v1 restoring a v2 archive extracts `.savegamebunker/` | missing; line 333 says a v1 reader "sees the same files" | Add, with the refusal below |
| Overlap text shrunk to the rule | mostly | Check lines 424-440 |
| ZIP entry times are DOS local, untrusted | missing | Add |
| Directory-entry durability not forced; exFAT/FAT32 have no metadata journal | missing | Add |
| Restore into a synced folder causes sync churn | missing | Add |
| Per-directory case-sensitive folders unsupported | missing | Add |
| Catalog field lost when v1 saves | missing | Add (see downgrade) |
| CRC not checked by .NET on read | yes | Keep |
| High Contrast paragraph (line 717) | stale, describes v1 | Replace: deferred in v2 |
| Portable run leaves settings, journals, logs in `%LOCALAPPDATA%` | facts present, note missing | Add to SPEC and README. The single-file exe also extracts native files under `%TEMP%\.net` [ASSUMED] |
| OneDrive online-only files unchecked (D-03) | missing | SPEC and README |
| Reproducibility claim | missing | SPEC and README |
| Performance figures | missing | SPEC |
| Downgrade then upgrade refusal | missing | Owner ruling |

## Milestone success criteria (question 7)

| §5 criterion | State | Evidence / to do |
|--------------|-------|------------------|
| Acceptance suite passes against `V2Driver` | Proven | 421 passed, 6 skipped, gate "355 of 358 _V2 pass", `pendingAllowedSlices` empty. Re-run after deletion |
| Wiki lint clean, exit-gate rules | Proven | 0 errors, 0 warnings; `ExitGatePassed = $true` |
| UI script passes, pitfalls tested or deferred | Nearly | 66 of 66 items have a result in 07-UAT/08-UAT. UIA-036 is recorded `fail`; its gap G-08-3 is `resolved`, no new `pass` recorded. Commit 746d6cd (14 fixes) came after the walk-throughs. Plan a short owner re-run: UIA-036 Browse, reopen list, failed restore, detail-pane buttons, window placement |
| Every SPEC Backup/Restore guarantee has a test; all crash points; recovery drill | Proven in phases 4-5 | Fault-injection and `RecoveryDrillTests`; re-check only if the SPEC rewrite adds a guarantee |
| Case (1): matching manifest over corrupt payload | Backup half proven | `ReuseTests.A_matching_manifest_over_a_corrupt_payload_is_never_reused_and_the_archive_is_kept` (BHV-BACKUP-305, Core). No test found that drives **restore** over that state; its safety copy uses the same `EnsureBackup` reuse code [ASSUMED]. It is also not in the acceptance suite although §5 says "acceptance tests". Recommend one `RestoreContract` test (a test, not a guard) |
| Case (2): saves only in unreadable subfolders | Proven | `RestoreContract.Restore_with_saves_only_in_an_unreadable_subfolder_stops_before_the_swap` |
| Upgrade drill | Proven | `V2/UpgradeDrillTests.cs` (BHV-BACKUP-355) and 07-UAT section 6 with a copy of a real v1 folder |
| Known limits in SPEC | Open | Table above |
| Linux build of Core and `V2Driver` | Proven | CI job `test-linux`, green on `dc50f77` |
| No preformatted UI text from services | Recorded | 02 VERIFICATION: CONT-04 satisfied (`Result`, `OperationError`, `ResxCoverageTests`). Cite it |
| Performance figures in SPEC | Open | Start with 100 games: 511, 517, 448, 473, 471 ms (07-UAT section 5, 07-14-SUMMARY); 250 games 1330 ms (no target). Sweep off the UI thread and MB/s display are covered by App tests. The "Reference machine" wording in 07-UAT is **blank** |
| Portable-run note | Open | REL-01 |
| Upgrader needs to do nothing | Proven for data (drill); packaging risk | No `games.json` in the zip |

## Release and merge mechanics (question 8)

### Facts

- `main` = `efa08d1` = `origin/main`, ancestor of `HEAD`; 893 commits ahead, no merge commits. `HEAD` `5444781` is one commit ahead of `origin/dev/refactoring`. [VERIFIED: git]
- Ruleset "Protect main": only no deletion and no non-fast-forward. No required checks, no required pull request. Ruleset "Protect release tags" (`v*`): no update, no deletion, admins may bypass. All three merge buttons are enabled. [VERIFIED: `gh api`]
- `github-pages` environment allows `main` and `v*` only, so Pages cannot deploy from `dev/refactoring`.
- v1.0.2 is "Latest" with zip and `.sha256`. It stays downloadable with no action.
- `release.yml` on a branch `workflow_dispatch` fails at the version pre-check by design (lines 16-19 comment).

### Dry run before the tag

In `release.yml`, take the version from the csproj when `github.ref_type != 'tag'`, and put `if: github.ref_type == 'tag'` on the "Create GitHub release" step and on the `attest` and `pages` jobs. Then `gh workflow run release.yml --ref dev/refactoring` builds, packs and uploads the artifact without publishing anything. This is a workflow change, not a new gate. [ASSUMED] that dispatching a branch runs that branch's version of an existing workflow file (documented GitHub behaviour, not tried). The dry run still needs a `## [2.0.0] - date` section.

### Order

1. Publish properties, manifest, exe name, `eol=lf`, `release.yml`.
2. Documentation, screenshot, CHANGELOG.
3. Delete `legacy/` and `Acceptance.V1` (last code commit).
4. Push `dev/refactoring`; CI and wiki-lint green; dry run; download the artifact; unzip over a copy of a v1 folder; start it.
5. **Blocking owner checkpoint:** history split.
6. Owner merges and pushes `main`; CI green.
7. Owner tags `v2.0.0` on the `main` commit; release, attest and pages run.
8. Verify assets, checksum, notes, guide site.

Set the CHANGELOG date to the intended tag day. A tag is hard to redo, so the dry run matters.

### History options (describe only; none performed)

| Option | Commits on `main` | Trade-off |
|--------|------------------|-----------|
| A. Fast-forward | 893 | No rewrite, hashes resolve; ignores the "one commit per phase" preference |
| B. Merge commit (`--no-ff`) | 893 + 1 | Same, plus a visible milestone boundary |
| C. Squash contiguous ranges (`git commit-tree` on boundary trees) | about 7 | Conflict-free; final tree identical to the tip; labels approximate where phases overlap |
| D. Regroup commits by phase scope | 9 | Exact labels; reordering interleaved commits means conflicts and untested intermediate trees |
| GitHub "Squash and merge" | 1 | Excluded by D-02 |
| GitHub "Rebase and merge" | 893 new hashes | Rewrites every hash and gains nothing [CITED: docs.github.com about-merge-methods] |

Overlap (by commit scope): phases 1, 2, 3 run one after another (phase 6's three commits sit inside 1-2's edge and span phase 2). Phase 5 runs beside 3 and 4. Phase 4 reaches into phase 7. Phase 7 spans all of phase 8. 35 commits have no phase scope. [VERIFIED: `git log` analysis]

Natural boundaries for option C (tip of each range):

| Range | Tip | Contents |
|-------|-----|----------|
| Phase 1 | `89744a9` | 164 phase-1 commits |
| Phases 2 and 6 | `ca7ea93` | |
| Phase 3 | `8d91085` | |
| Phases 4 and 5 | `0a0a986` | 112 + 106 commits, inseparable without regrouping |
| Phase 7 | `8573473` | |
| Phase 8 (+ 7 late phase-7 commits) | `dc50f77` | |
| Phase 9 | tip | |

Whether each boundary tree builds green was not checked.

### Downgrade from 2.0.0 to 1.0.2 (REL-03)

- v2 adds **no** catalog field. v1 writes only `backupRoot`, `games[].id/displayName/saveDirTemplate`; any other entry that v2 would have preserved is dropped, and comments are dropped as before. `games.json.bak` may exist. [VERIFIED: v1.0.2 `Models/Catalog.cs`, `GameCatalog.cs:~200`; `CatalogFile.cs:300-330`]
- `settings.json`, journals, log and `proven-equal.txt` are ignored by v1.
- v1 does not read journals. An interrupted v2 restore must be finished in v2 first; v1 deletes `*.savegamebunker-restore-tmp-*` folders on its next restore and ignores `-old-` and `-trash-` folders. [VERIFIED: v1.0.2 `RestoreService.cs` `CleanStaleRestoreTemp`; `RestorePlan.cs:48-54`]
- v2 safety copies have ordinary names, so v1's several-games restore can pick a safety copy as "newest" (v1 skips only `-pre-restore` and `-partial`). [VERIFIED: v1.0.2 `GameActions.cs:153`; `RestoreActions.cs:87-94`]
- v1 restoring a v2 archive extracts `.savegamebunker/` into the save folder, and v1's next backup packs it.
- **Reproduced:** if the saves changed after that, v2 **refuses to restore** that v1 backup (`RestoreFailed`; the stale manifest does not match the files). If nothing changed, it restores. The ZIP stays readable in Explorer. [VERIFIED: probe test in a scratch clone, both cases] Advice for the notes: before going back, or after restoring in v1, delete the `.savegamebunker` folder from the save folder.

## Branch-only hashes (question 9)

Outside `.planning/`: **11 files, 18 occurrences, 12 distinct hashes.** [VERIFIED: scan of tracked files against `git rev-list main..HEAD`]

| Count | File |
|-------|------|
| 4 | `docs/wiki/pitfalls/folder-swap-on-windows.md` |
| 3 | `docs/wiki/log.md` |
| 2 | `docs/wiki/behaviors/settings-and-log.md` |
| 2 | `docs/wiki/behaviors/ui-shell.md` |
| 1 | `behaviors/archive-relocation.md`, `catalog-save.md`, `known-games-scan.md`, `restore-recovery.md`, `restore-swap.md`, `concepts/fixture-corpus.md` |
| 1 | `tests/SavegameBunker.Acceptance/Fixtures/README.md` |

**Lint consequence:** 10 distinct branch-only hashes are frontmatter `sources:` entries in 8 pages. `lint-wiki.ps1` checks each with `git cat-file -e "$hash^{commit}"` (line 154). After a rewrite (option C or D) they resolve only while `origin/dev/refactoring` exists; D-01 gives no tag. Recommendation: before the checkpoint, replace those `sources:` hashes with an accepted non-hash form (repository document or `path`), and reword the prose mentions. Then every history option is free. Accepted forms: `path@v1.0.2`, commit hash, repository document, `.planning` path, `../sources` link (`lint-wiki.ps1:169`).

## Standard Stack

No new library or package. Existing: .NET SDK 10 (`global.json`), WPF-UI 4.3.0, CommunityToolkit.Mvvm 8.4.2, Zensical 0.1.1 (CI only), `zip`, `sha256sum`, `gh`, actions pinned by SHA.

### Package Legitimacy Audit

Not applicable: this phase installs no new package.

## Architecture Patterns

```text
tag v2.0.0
  -> test.yml (windows: solution; ubuntu: Core + V2 acceptance)
  -> release job: version pre-check (csproj, CHANGELOG)
       -> publish App (single file) -> publish/
       -> build guide en, de        -> publish/help/
       -> LICENSE + notices         -> publish/
       -> normalised zip + sha256   -> artifact
       -> gh release create (tag only)
  -> attest (tag only) -> pages (tag only)
```

Target zip root: `SavegameBunker.exe`, `help/en/`, `help/de/`, `LICENSE.txt`, `THIRD-PARTY-NOTICES.txt`. No `games.json`, no `.xml`, no `.pdb`.

## Don't Hand-Roll

| Problem | Don't build | Use instead |
|---------|-------------|-------------|
| Reproducibility checking | a new CI gate (frozen) | one manual double publish with `sha256sum`, recorded in the verification |
| Notice collection | a license-scanner package | `cat` of the files in the restored package folders |
| History regrouping | an interactive rebase | `git commit-tree` on boundary trees, only after the owner's OK |
| Screenshot | a new capture tool | owner capture, or the existing scripts in `.planning/phases/06-design/capture` [ASSUMED they adapt to v2] |

## Runtime State Inventory

| Category | Found | Action |
|----------|-------|--------|
| Stored data | Users' `games.json` and backup folders from v1. Developer machine: `%LOCALAPPDATA%\SavegameBunker` from v2 test runs | No migration; do not ship `games.json` |
| Live service config | GitHub rulesets, `github-pages` environment (`main`, `v*`), README badge on `test.yml` | No change needed |
| OS-registered state | None: the app registers nothing (no registry, no tasks) | none |
| Secrets/env vars | Only `github.token`; no secret referenced | none |
| Build artifacts | Local `bin/`, `obj/` under `legacy/` and `Acceptance.V1` stay after `git rm` | Delete the leftover folders locally |

## Common Pitfalls

1. **Zip carries `games.json`** and overwrites a catalog on upgrade. Check the zip listing in the dry run.
2. **Assembly rename without pack URIs:** tokens, icons and theme fail at run time.
3. **`legacy` deleted before the workflow is repointed:** tag run fails. Both must be on `main` before the tag.
4. **CHANGELOG `## [` inside the 2.0.0 section** cuts the release notes.
5. **`.gitattributes` order:** `eol=lf` above the fixtures `-text` rule; a later rule wins.
6. **Rewritten history breaks wiki lint** (see question 9).
7. **`CiWorkflowTests` is a text guard** over `test.yml`; change it in the same commit.
8. **SPEC rewrite drifts from wiki anchors:** lint resolves `SPEC.md#anchor` links; run it after every SPEC commit.
9. **pip install runs third-party code in the job with `contents: write`** before the artifact is zipped. See security.

## Code Examples

```xml
<!-- src/SavegameBunker.App/SavegameBunker.App.csproj; pattern from legacy/SavegameBunker/SavegameBunker.csproj -->
<PropertyGroup>
  <AssemblyName>SavegameBunker</AssemblyName>
  <ApplicationManifest>app.manifest</ApplicationManifest>
</PropertyGroup>
<PropertyGroup Condition="'$(PublishSingleFile)' == 'true'">
  <SelfContained>true</SelfContained>
  <RuntimeIdentifier>win-x64</RuntimeIdentifier>
  <IncludeNativeLibrariesForSelfExtract>true</IncludeNativeLibrariesForSelfExtract>
</PropertyGroup>
```

```bash
dotnet publish src/SavegameBunker.App/SavegameBunker.App.csproj -c Release \
  -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true \
  -p:EnableWindowsTargeting=true -p:DebugType=none -p:DebugSymbols=false \
  -p:PublishDocumentationFiles=false -p:BuildDate="$release_date" -o publish
```

## Environment Availability

| Dependency | Required by | Available | Version | Fallback |
|------------|------------|-----------|---------|----------|
| .NET SDK | build, publish | yes | 10.0.405 local | - |
| PowerShell | lint, gate | yes | 7.7.1 | - |
| Docker | Linux leg | yes | 29.10.2 | CI `test-linux` |
| `gh` | dry run, release check | yes | authenticated | web UI |
| Python | guide build | yes | 3.15.3 (Zensical 0.1.1 installed in a venv) | CI |
| `zip` | packaging | no (Windows) | - | runs on the Linux runner only |
| OneDrive client | D-03 checks | no | - | named limit |

No missing dependency blocks the phase.

## Validation Architecture

### Test Framework
| Property | Value |
|----------|-------|
| Framework | xUnit v3 (`xunit.v3.mtp-off` 4.0.4) with `Microsoft.NET.Test.Sdk` 18.12.0 |
| Config | `tests/Directory.Build.props`, `scripts/skip-allowance.json` |
| Quick run | `dotnet test tests/SavegameBunker.Core.Tests -c Release` (about 2.5 min) |
| Full suite | `dotnet test SavegameBunker.sln -c Release --logger trx --results-directory TestResults` then `pwsh -NoProfile -File scripts/check-test-skips.ps1 -ResultsDir TestResults -AllowanceFile scripts/skip-allowance.json -MinV2Results 1` (about 3.5 min) |

Use a fresh results folder; old `.trx` files in `TestResults/` are read by the gate.

### Phase Requirements to Test Map
| Req | Behaviour | Type | Command | Exists |
|-----|-----------|------|---------|--------|
| REL-01 | Links and anchors in docs resolve | lint | `pwsh -NoProfile -File scripts/lint-wiki.ps1` | yes |
| REL-01 | Guide builds, offline links work | script | `python -m zensical build` per language, `python scripts/verify_help_pack_hrefs.py` | yes |
| REL-01 | Known limits present | manual | checklist against the table above | n/a |
| REL-02 | Same commit publishes the same exe | manual, one-off | publish into two clones, compare `sha256sum` | n/a |
| REL-03 | v1.0.2 assets present; notes carry the fallback text | manual | `gh release view v1.0.2 --json assets`; read the dry-run `notes.md` | n/a |
| REL-04 | Suite, zero pending | unit/acceptance | full suite + gate | yes |
| REL-04 | Zip content and upgrade | manual smoke | unzip over a copy of a v1 folder, start, list, back up, restore | n/a |
| REL-04 | §5 case (1) on restore | acceptance | new `RestoreContract` test | **no, Wave 0** |

### Sampling Rate
- Per task commit: build plus the affected test project; lint when docs or tests change.
- Per wave: full suite and gate.
- Phase gate: CI green on `dev/refactoring`, dry run, owner acceptance; after the tag, check the release.

### Wave 0 Gaps
- [ ] `RestoreContract` test for case (1), if the owner or planner wants §5 met literally.

## Security Domain

### Applicable ASVS Categories
| Category | Applies | Control |
|----------|---------|---------|
| V2 Authentication | no | no accounts |
| V3 Session Management | no | - |
| V4 Access Control | yes (CI) | workflow `contents: read`; write only in the release job; tag and main rulesets |
| V5 Input Validation | yes (CI) | version and date pre-checks; app input handling unchanged in this phase |
| V6 Cryptography | yes (integrity) | SHA-256 sidecar and `attest-build-provenance`; no code signing (OD5) |
| V14 Configuration / supply chain | yes | actions pinned by SHA; exact NuGet versions; `persist-credentials: false` |

### Threats in the release pipeline
| Pattern | STRIDE | Mitigation |
|---------|--------|-----------|
| `pip install` of unpinned transitive packages in the job that holds `contents: write` and produces the exe | Tampering / Elevation | Best: build the guide in a `contents: read` job and pass it as an artifact (as `pages.yml` already splits). Minimum: publish and hash the exe before the pip step |
| Poisoned NuGet or pip cache restored into the release build | Tampering | No cache in the release job |
| Script injection through a tag name (`steps.version.outputs.version` is interpolated into `run:`) | Tampering | Pre-check pattern is a glob; only users who can push tags reach it. Pass values through `env:` if the step is touched |
| Moved action tag | Tampering | Already SHA-pinned |
| Release published from the wrong commit | Spoofing | Tag only on the `main` commit; tag ruleset forbids updates |
| Secrets or personal paths in shipped files | Information disclosure | `DebugType=none`, `ContinuousIntegrationBuild`; screenshot and guide with invented data |

`SHA-256` in the notes and attestation cover the zip; users can run `gh attestation verify <zip> --repo <owner>/<repo>` [ASSUMED command form].

## State of the Art

| Old (v1.0.2 pipeline) | New | Impact |
|-----------------------|-----|--------|
| publish `legacy/` | publish `src/SavegameBunker.App` | properties move to the v2 csproj |
| `zip -r` | sorted, fixed-time, `-X` zip | repeatable |
| zip has `games.json` | zip has notices, no catalog | safe upgrade |

## Assumptions Log

| # | Claim | Section | Risk if wrong |
|---|-------|---------|---------------|
| A1 | The published single-file v2 exe starts and loads theme, icons and WPF-UI resources | Publish gap | Release is broken; covered by the smoke step |
| A2 | The CRLF/LF difference comes from raw string literals and similar embedded text | Determinism | `eol=lf` is required anyway |
| A3 | `setup-dotnet` installs the newest matching SDK and the publish takes its runtime pack | Determinism | Claim wording too weak or too strong |
| A4 | A branch `workflow_dispatch` runs the branch's `release.yml` | Dry run | Dry run needs another route |
| A5 | Restore's safety copy refuses the corrupt archive through the same reuse code | Criteria | §5 case (1) half unproven |
| A6 | `$ImageOS` / `$ImageVersion` exist on the runner | Determinism | Summary line is empty |
| A7 | Single-file native extraction writes under `%TEMP%\.net` | Known limits | Wrong sentence in the portable note |
| A8 | The Phase 6 capture scripts adapt to v2 | Don't hand-roll | Owner takes the screenshot |
| A9 | A short notice with links is enough for the Microsoft license terms | Notices | Legal exposure; see Open Questions |

## Open Questions (RESOLVED)

1. **Downgrade-then-upgrade refusal: document only, or change the code before release?**
   - Known: reproduced; data stays readable in Explorer.
   - Unclear: whether the owner accepts it as a named limit.
   - Recommendation: document in release notes and SPEC; no code change.
   - RESOLVED (D-04): the code changes, v2 restores such a backup after a question.
2. **Microsoft license terms for the self-contained exe: what goes into the notices?**
   - Known: MIT texts in the packages; Microsoft states .NET Library License and Windows SDK license for the Windows binaries, with flow-down and indemnity clauses.
   - Unclear: how much the owner wants to do.
   - Recommendation: ship all package files, the wpf notices and a header with links to both Microsoft licenses. Framework-dependent publishing would avoid it but breaks "nothing to install".
   - RESOLVED (D-06): all package notices plus links to both Microsoft licenses.
3. **Reproducibility wording:** the SDK is downloaded, not part of the image. Keep "rebuild on the same CI image" (locked by REL-02) and add the SDK version to the release notes, or reword to "same image and SDK", or pin the SDK exactly in `global.json`?
   - Recommendation: keep the wording, record both versions.
   - RESOLVED (D-07): wording stays, exe only, SDK version and runner image recorded.
4. **History split** (D-02): decided at the checkpoint.
   - RESOLVED (D-02): owner decides at the blocking checkpoint, not one single commit.
5. **Is `origin/dev/refactoring` kept after the merge?** It decides whether branch hashes resolve.
   - Recommendation: remove the dependency before the checkpoint so the answer does not matter.
   - RESOLVED (D-08): the hash dependency is removed first; keeping the branch is asked at the checkpoint.
6. **Reference machine wording** for the performance figures in SPEC (blank in 07-UAT).
   - RESOLVED (D-10): generic hardware description, confirmed by the owner at the checkpoint.
7. **39 "planner default, owner to confirm" rows in the public `docs/DECISIONS.md`:** settle them for v2.0.0 or leave them?
   - RESOLVED (D-05): confirmed as a block, marker removed.

## Sources

### Primary (HIGH)
- Repository files and git history at `5444781`; `v1.0.2` sources via `git show`
- Experiments in scratch clones under the session scratchpad: publish comparisons, container run, deletion trial, full suite, downgrade probe
- `gh api` / `gh release view` on the project repository
- Restored NuGet packages (license files)

### Secondary (MEDIUM)
- https://github.com/dotnet/core/blob/main/license-information.md
- https://github.com/dotnet/core/blob/main/license-information-windows.md
- https://dotnet.microsoft.com/en-us/dotnet_library_license.htm
- https://github.com/dotnet/wpf/blob/main/THIRD-PARTY-NOTICES.TXT
- https://github.com/actions/setup-dotnet/blob/main/README.md
- https://docs.github.com/en/repositories/configuring-branches-and-merges-in-your-repository/configuring-pull-request-merges/about-merge-methods-on-github

## Metadata

**Confidence:** inventory and build behaviour HIGH; documentation gap MEDIUM (guide pages sampled, not all read); licenses MEDIUM; runner behaviour LOW.
**Research date:** 2026-12-28
**Valid until:** 2027-01-27; sooner if the SDK or a package changes.
