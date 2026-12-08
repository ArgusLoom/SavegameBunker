---
phase: 01-knowledge-capture
reviewed: 2026-12-09T00:00:00Z
depth: standard
files_reviewed: 68
files_reviewed_list:
  - .gitattributes
  - .github/workflows/test.yml
  - .github/workflows/wiki-lint.yml
  - .gitignore
  - SavegameBunker.sln
  - scripts/check-test-skips.ps1
  - scripts/inventory-v1-tests.ps1
  - scripts/lint-wiki.ps1
  - scripts/skip-allowance.json
  - scripts/test-scripts.ps1
  - scripts/test-vocabulary.psd1
  - .planning/phases/01-knowledge-capture/check-returns-merged.ps1
  - src/SavegameBunker/SavegameBunker.csproj
  - tests/SavegameBunker.Acceptance.V1/*.cs and SavegameBunker.Acceptance.V1.csproj (19 files)
  - tests/SavegameBunker.Acceptance/Contracts/*.cs (9 files)
  - tests/SavegameBunker.Acceptance/Driver/*.cs (8 files; skimmed)
  - tests/SavegameBunker.Acceptance/FixtureIntegrity/FixtureIntegrityTests.cs
  - tests/SavegameBunker.Acceptance/Infrastructure/DecisionSkipReason.cs
  - tests/SavegameBunker.Acceptance/InfrastructureTests/DecisionSkipReasonTests.cs
  - tests/SavegameBunker.Acceptance/LayoutSelfTests/LayoutGeneratorSelfTests.cs
  - tests/SavegameBunker.Acceptance/LayoutSelfTests/TempRootSelfTests.cs
  - tests/SavegameBunker.Acceptance/Layouts/Capabilities.cs
  - tests/SavegameBunker.Acceptance/Layouts/CloudPlaceholderProbe.cs
  - tests/SavegameBunker.Acceptance/Layouts/FileHold.cs
  - tests/SavegameBunker.Acceptance/Layouts/LayoutGenerator.cs
  - tests/SavegameBunker.Acceptance/SavegameBunker.Acceptance.csproj
  - tests/SavegameBunker.Acceptance/World/ArchiveInspector.cs
  - tests/SavegameBunker.Acceptance/World/RecordingProgress.cs
  - tests/SavegameBunker.Acceptance/World/TempRoot.cs
  - tests/SavegameBunker.Acceptance/World/TestWorld.cs
  - tests/SavegameBunker.FixtureGen/Program.cs
  - tests/SavegameBunker.FixtureGen/SavegameBunker.FixtureGen.csproj
findings:
  critical: 0
  warning: 17
  info: 7
  total: 24
  necessity: 1
status: issues_found
---

# Phase 1: Code Review Report

**Reviewed:** 2026-12-09
**Depth:** standard
**Files Reviewed:** the scope listed above (Contracts and Driver files were read in full where they carry safety or gate weight, skimmed and pattern-scanned elsewhere)
**Status:** issues_found

## Summary

No finding reaches Critical: nothing here ships in the app, and no code path follows a link out of a TempRoot or touches real user data in the way the suite runs today. `TempRoot` cleanup is sound (it reads attributes without following links, unlinks reparse points as entries, and re-checks the boundary on every child). The CI action pins resolve to the tags named in their comments (checked with `gh api`). The 40 script self-tests and the wiki lint pass locally.

The weaknesses are in gate integrity and test validity. I confirmed three gate holes by experiment on a scratch copy of the repo: a wiki `Test` line without backticks is never checked against the code (WR-01), a single-line `[Fact] public ...` contract method skips the trait check (WR-02), and a literal NUL byte makes git treat a 641-line contract file as binary (WR-08). The skip gate accepts any free-text `platform:` reason and any accepted `decision:` ID in any `_V1` class (WR-03), and it does not require a single V1 result (WR-04). The remaining warnings cover CI hygiene, layout-generator confinement, and a few tests that are order-dependent or machine-dependent.

Necessity was assessed per `necessity-review.md`; one Info finding results (IN-06). Compile diagnostics were not reported; the solution builds with `-warnaserror` per the task note.

## Warnings

### WR-01: lint-wiki accepts a `Test` line that is not a backticked key and never checks it against the code

**File:** `scripts/lint-wiki.ps1:275-280` (and `Close-Entry`, `scripts/lint-wiki.ps1:144-150`)
**Issue:** An entry is complete as soon as `Fields['Test']` holds any non-empty text (line 278). The existence and Behavior-trait check only runs when the value starts with a backtick (line 279, `^`([^`]+)``). A line such as `- **Test:** NoSuchContract.Nothing (acceptance suite)` therefore passes both the entry-completeness rule and the test-link rule. Verified on a scratch copy: with the backticked form and `-ExitGate on` the lint reports "names test 'NoSuchContract.Nothing', which was not found"; with the backticks removed the error disappears. A typo or a missing backtick silently turns a verified wiki-to-test link into free text. Only the first backticked token is also checked when a line names several tests.
**Fix:** Treat a `Test` field whose value does not match `^`[A-Za-z_]\w*\.[A-Za-z_]\w*`` as an error, and queue every backticked `Class.Method` in the value:
```powershell
if ($name -eq 'Test') {
    $keys = [regex]::Matches($value, '`([A-Za-z_]\w*\.[A-Za-z_]\w*)`')
    if ($keys.Count -eq 0) { Write-Finding 'error' $rel "line $($i + 1): $($entry.Id) Test line names no backticked Class.Method" }
    foreach ($k in $keys) { $testLines.Add([pscustomobject]@{ Id = $entry.Id; Test = $k.Groups[1].Value; File = $rel; Line = $i + 1 }) }
}
```

### WR-02: A single-line `[Fact] public ...` contract test evades the Behavior/Slice trait rule

**File:** `scripts/lint-wiki.ps1:337-357`
**Issue:** Every line that starts with `[` is handled as an attribute line and ends in `continue` (line 356). A method written as `[Fact] public void X() { }` on one line is never matched by `$methodRe`, so the "needs both a Behavior and a Slice trait" check (line 362) never runs for it, and it is also absent from `$methods`. Verified: a scratch `Contracts/ZContract.cs` with `[Fact] public void No_traits_at_all() { }` produced no finding, while the same method on two lines was flagged. The lint's guarantee that every contract test carries traits can be bypassed by formatting.
**Fix:** After the attribute scan, strip leading `[...]` groups and fall through to the method match when text remains, or fail when a `[Fact]`/`[Theory]` line also contains `(Task|ValueTask|void)\s+\w+\s*\(`:
```powershell
$rest = $l -replace '^\s*(\[[^\]]*\]\s*)+', ''
if ($rest.Trim()) { $l = $rest } else { continue }   # then let the class/method rules below see $l
```

### WR-03: The skip gate does not constrain `platform:` reasons or tie `decision:` skips to a Decision trait

**File:** `scripts/check-test-skips.ps1:105-123`
**Issue:** After the prefix check, a `platform:` skip is accepted with any text, and nothing caps how many there are. `Assert.Skip("platform: x")` in any test, contract or not, passes the gate, so the closed vocabulary (CONVENTIONS section 4: "`Capabilities` probes only") is not enforced for the one prefix that has no allowance file. A `decision:OD13` skip is accepted in any class ending `_V1` for any accepted ID, whether or not the test carries that `Decision` trait, so a hand-written `[Fact(Skip = "decision:OD1")]` hides a behaviour test from v1 and the gate prints green. CONVENTIONS section 3 says decision skips are "never by hand", but the gate cannot tell.
**Fix:** Add `PlatformCapabilities = @('symlink','junction','deny-acl','file-lock','cloud-placeholder')` to `test-vocabulary.psd1` and require `^platform: (<alt>) ` in the gate. For decisions, have the lint (which already parses traits) emit or compare the set of `Class.Method` that carry a `Decision` trait, and have the gate require each `decision:` skip's test name to be in that set (or at least that the count of decision skips equals the count of Decision-tagged contract methods times subclasses).

### WR-04: The skip gate passes when the V1 project produced zero results

**File:** `scripts/check-test-skips.ps1:63-64, 98, 144-147`
**Issue:** `$countsV1` is only reported in the step summary. The "no test results" error fires only when the whole run has zero results. If `SavegameBunker.Acceptance.V1` discovers nothing (runner adapter not loaded, wrong output folder, a project dropped from the solution), `dotnet test` exits 0 with a warning and the Acceptance and Tests projects still supply results, so the gate stays green while the phase's actual deliverable (contracts running on v1) is not run. This is exactly the "zero results must not look green" case the script header names, applied at the wrong granularity.
**Fix:** Add a parameter (for example `-MinV1Results`, default 1 in CI) and fail with a named finding when `$countsV1 -lt $MinV1Results`. A stricter variant compares `$countsV1` with a count derived from the contracts.

### WR-05: `hashFiles` guard lets a change that removes or renames the gate pass silently

**File:** `.github/workflows/test.yml:58`
**Issue:** `if: hashFiles('scripts/check-test-skips.ps1') != ''` skips the gate when the file is absent. The comment explains the intent (hotfixes on `main` have no `scripts/`), but the same condition also turns a pull request that deletes or renames the script, or a path typo, into a green run with no gate. On `dev/refactoring` the script is required, so the guard buys nothing there.
**Fix:** Apply the guard only where it is needed, for example `if: hashFiles('scripts/check-test-skips.ps1') != '' || github.ref_name == 'dev/refactoring' || github.base_ref == 'dev/refactoring'` combined with a step that fails when the script is missing on those refs. At minimum add a plain `Test-Path` check that fails the job on `dev/refactoring`.

### WR-06: wiki-lint path filter misses files the lint reads and links to

**File:** `.github/workflows/wiki-lint.yml:14-25`
**Issue:** The filter covers `docs/wiki/**`, `tests/**`, `scripts/**` and the workflow. The lint also resolves relative links from wiki pages to `SPEC.md`, `CLAUDE.md`, `CHANGELOG.md`, `README.md`, other `docs/**` files and `src/**` (the wiki's `sources:` forms name them, and `lint-wiki.ps1:131-132` checks that link targets exist). Deleting or renaming one of them does not trigger the workflow, so the broken link shows up later at an unrelated change. `global.json`/`Directory.Build.props` do not matter to the lint, but `docs/**` outside the wiki does.
**Fix:** Add `docs/**`, `SPEC.md`, `CLAUDE.md`, `README.md`, `CHANGELOG.md`, `src/**` to both `paths:` lists, or drop the filter and run on every push and pull request (the job is short).

### WR-07: Both workflows lack `timeout-minutes` and `concurrency`

**File:** `.github/workflows/test.yml:25`, `.github/workflows/wiki-lint.yml:31`
**Issue:** A hung `dotnet test` (the suite holds file locks, creates junctions and spawns `cmd.exe`) or a hung `git fetch` runs until the 6-hour default. Repeated pushes to `dev/refactoring` also queue duplicate runs because there is no `concurrency` group with `cancel-in-progress`.
**Fix:**
```yaml
jobs:
  test:
    runs-on: windows-latest
    timeout-minutes: 30
concurrency:
  group: ${{ github.workflow }}-${{ github.ref }}
  cancel-in-progress: true
```
(The `workflow_call` use from `release.yml` should not cancel a release; scope `cancel-in-progress` to `github.event_name != 'workflow_call'`.)

### WR-08: `RobustnessContract.cs` contains a literal NUL byte, so git treats it as binary

**File:** `tests/SavegameBunker.Acceptance/Contracts/RobustnessContract.cs:48`
**Issue:** Byte offset 2218 (line 48, inside the `HostileStrings` array) is a raw `0x00` inside a string literal, where `"\0"` was almost certainly intended. `git diff --stat 852a23c HEAD` reports `Bin 0 -> 28637 bytes`, `grep` reports "binary file matches", and the Read tool refuses to edit it. The file (641 lines, BHV-ROBUST-001..020) can never be reviewed as a diff, and any future text-merge or `.gitattributes` EOL handling treats it unpredictably. It compiles, so nothing else flags it.
**Fix:** Replace the NUL byte with the escape sequence and commit as text:
```csharp
"\0",
```
Then confirm with `git diff --stat` that the file is no longer binary.

### WR-09: `CreateJunction` reads stdout before waiting, so its 15-second timeout cannot fire

**File:** `tests/SavegameBunker.Acceptance/Layouts/LayoutGenerator.cs:269-276`
**Issue:** `process.StandardOutput.ReadToEnd()` and `StandardError.ReadToEnd()` run before `WaitForExit(15_000)`. Both block until the child closes its pipes, so if `cmd.exe` or `mklink` hangs the call never reaches the timeout and the test host (and the CI job, see WR-07) hangs. Reading stdout fully before stderr can also deadlock if stderr fills its pipe buffer. The "did not finish within 15 seconds" branch is effectively dead code.
**Fix:** Start both reads as tasks and wait with the timeout:
```csharp
var outTask = process.StandardOutput.ReadToEndAsync();
var errTask = process.StandardError.ReadToEndAsync();
if (!process.WaitForExit(15_000)) { process.Kill(entireProcessTree: true); throw new IOException("mklink /J did not finish within 15 seconds."); }
Task.WaitAll(outTask, errTask);
```

### WR-10: Layout-generator confinement is lexical only and accepts any `sbk-*` folder

**File:** `tests/SavegameBunker.Acceptance/Layouts/LayoutGenerator.cs:193-224`
**Issue:** `EnsureInsideTestRoot` checks that `GetFullPath(path)` starts with `<temp>\sbk-`. It does not resolve links and it does not tie the path to the caller's own `TempRoot`. `DenyRead`, `DenyReadSubfolderOnly` and `EmptySubfolders` take plain strings, so a path that runs through a junction or symlink inside a root (the suite creates these on purpose) passes the check and then applies a Deny ACE, or creates folders, at the link target outside the root. `TempRoot` cleanup does not enter links, so it also never resets that ACE. Any other `%TEMP%\sbk-*` folder (another run's root, an unrelated user folder with that prefix) is accepted too. No current test does this, but the class summary promises that "a layout can never reach into real user data".
**Fix:** Walk the components from the `sbk-*` folder down and reject any entry with `FileAttributes.ReparsePoint`; accept a `TempRoot` parameter (or a `root.Contains(path)` check) instead of re-deriving the prefix:
```csharp
for (var p = full; p.Length > rootPath.Length; p = Path.GetDirectoryName(p)!)
    if (Directory.Exists(p) && File.GetAttributes(p).HasFlag(FileAttributes.ReparsePoint))
        throw new InvalidOperationException($"Refusing to build a layout through the link '{p}'.");
```

### WR-11: `SweepStale` deletes any `sbk-*` folder, and a self-test runs it on the real temp folder

**File:** `tests/SavegameBunker.Acceptance/World/TempRoot.cs:81`; `tests/SavegameBunker.Acceptance/LayoutSelfTests/TempRootSelfTests.cs:168`
**Issue:** `Directory.EnumerateDirectories(temp, "sbk-*")` matches any folder whose name starts with `sbk-`, not only folders this class created (`sbk-` plus 8 lower-case hex digits). Anything else under `%TEMP%` with that prefix and a creation time older than the cutoff (a user's own `sbk-notes`, another tool's scratch) is removed, with its ACLs reset first. `SweepStale_removes_only_old_sbk_folders...` runs it against the machine's real temp folder, so every local run of the suite does this. Folders are only link-safe, not name-safe.
**Fix:** Filter by the exact shape and keep the self-test local to folders it created:
```csharp
foreach (var dir in Directory.EnumerateDirectories(temp, FolderPrefix + "*")
             .Where(d => Regex.IsMatch(System.IO.Path.GetFileName(d), "^sbk-[0-9a-f]{8}$")))
```

### WR-12: `A_probe_leaves_nothing_behind` is order-dependent and usually vacuous

**File:** `tests/SavegameBunker.Acceptance/LayoutSelfTests/LayoutGeneratorSelfTests.cs:345-355`; `tests/SavegameBunker.Acceptance/Layouts/Capabilities.cs:129-134`
**Issue:** Each probe runs once per process and caches its result keyed on the first directory it was asked about (`_result ??= new Lazy(...)`). The test calls the probes with its own fresh root and asserts the root is empty. Once any earlier test in the process has called `Capabilities.X`, the probe does not run again, nothing is created in this root, and `Assert.Empty` passes trivially. The cleanup guarantee (`RemoveTree(scratch, scratch)` in `Probe.Execute`) is only verified when this test happens to execute first.
**Fix:** Expose an internal `Capabilities.RunUncached(string dir)` (or a `Probe.Reset()` for tests) and call it here, so the test exercises `Execute` every time.

### WR-13: Paths contracts fail hard, instead of skipping, on machines with relocated or missing known folders

**File:** `tests/SavegameBunker.Acceptance/Contracts/PathsContract.cs:357, 371, 559-570`
**Issue:** `RequireDocuments`/`RequireSavedGames` use `Assert.NotNull`, and BHV-PATHS-024/025 assert `StartsWith(driver.Folders.UserProfile, ...)`. `V1Driver.Folders` reads the real machine (`SHGetKnownFolderPath`, `SpecialFolder.MyDocuments`). On a machine where Documents or Saved Games is redirected outside the profile, or Saved Games does not resolve, these tests fail even though the engine is correct. CONVENTIONS section 3 says an unavailable capability is `Assert.Skip(why)` with a `platform:` reason; here it is a failure, which also makes the suite machine-dependent while the app's own reason for `%DOCUMENTS%`/`%SAVEDGAMES%` is that those folders do move.
**Fix:** Return a `platform:` skip reason when the folder is null or lies outside `UserProfile` (for example `Assert.Skip("platform: known-folder Documents is outside the user profile")`), and add that capability to the gate vocabulary (see WR-03).

### WR-14: BHV-ROBUST-019 only detects a write outside the root, it does not confine or clean it

**File:** `tests/SavegameBunker.Acceptance/Contracts/RobustnessContract.cs:476-503`
**Issue:** The hostile archive contains the entry `C:x`. An engine that extracts it naively writes to `Path.GetFullPath("C:x")`, which is the process's current directory on drive C (or `C:\x` at the drive root), outside the `TestWorld`. The test records the file's timestamp beforehand and asserts afterwards, but a regression leaves the stray file behind (and overwrites it if it existed, since only the timestamp is compared). The class comment says the hostile archive is only ever restored "as copies inside a TestWorld", which is true of the archive and not of the entries' targets.
**Fix:** Put the cleanup in a `finally` that deletes `driveRelative` when it did not exist before, and assert on its non-existence rather than on the timestamp when it did not pre-exist.

### WR-15: `V1Driver.BackupAsync` maps every unusable backup root to `BackupRootUnavailable` and discards v1's own text

**File:** `tests/SavegameBunker.Acceptance.V1/V1Driver.Backup.cs:82-86` (compare `V1Driver.Restore.cs:46-48`, `V1Driver.Catalog.cs:170-172`)
**Issue:** The class documentation promises that the driver never guesses what a v1 message means and fails closed on unfamiliar text. When `TryResolveBackupRoot` fails, `BackupAsync` returns `Failed(BackupRootUnavailable)` without consulting `context.BackupRootError`, so an unresolvable variable, an empty template and a relative path all read as "unavailable". `ListArchivesAsync` and `ComputeSaveDataSizeAsync` also drop the error. `ResolveBackupRoot` (Catalog slice) and `RestoreAsync` do look at the message. A v1 change that turned one failure kind into another cannot surface through this path.
**Fix:** Map `context.BackupRootError` through `PathRules` and return a distinct code, or throw `UnmappedV1MessageException` for text that is not one of the known `PathRules`, as the restore path does.

### WR-16: `sources:` forms are prefix matches with no existence check

**File:** `scripts/lint-wiki.ps1:67-73, 232-235`
**Issue:** `'^(SPEC\.md|docs/|CHANGELOG\.md|README\.md)'` and `'^\.planning/'` match any string with that prefix, so `docs/does-not-exist.md`, `SPEC.mdx` or `.planning/typo` pass. `'^[0-9a-f]{7,40}\b'` matches any 7-plus-letter word built from a-f (for example `effaced`), with no `git cat-file` check. Only the `@v1.0.2` form is verified against the tag. For pages whose whole value is provenance (invariants, behaviors, cases) this lets invented sources through.
**Fix:** Anchor the forms (`^(SPEC\.md|CHANGELOG\.md|README\.md|docs/[\w./-]+)(#[\w-]+)?$`), check that non-tag path sources exist (`Test-Path` under `$repoRoot`), and verify hash sources with `git -C $repoRoot cat-file -e "$hash^{commit}"`.

### WR-17: A relative link written as a Windows drive path bypasses the "leaves the repository" rule

**File:** `scripts/lint-wiki.ps1:136`
**Issue:** `$Target -match '^([a-z][a-z0-9+.-]*:|#)'` is case-insensitive and allows a one-letter scheme, so `[x](C:/Users/me/notes.md)` and `[x](c:\secret)` are treated as external URLs and returned as OK instead of being reported as leaving the repository. On the Linux CI runner such a link is also dead.
**Fix:** Require at least two scheme characters, or test for a drive letter first:
```powershell
if ($Target -match '^[A-Za-z]:[\\/]') { Write-Finding 'error' $Rel "line ${LineNo}: link '$Target' leaves the repository"; return }
if ($Target -cmatch '^([a-z][a-z0-9+.-]+:|#)') { return }
```

## Info

### IN-01: Skip-gate details: `pending:` slice pattern is unanchored and reasons are echoed into workflow commands

**File:** `scripts/check-test-skips.ps1:44, 125`
**Issue:** `$reason -cmatch 'slice=(\w+)'` accepts `slice=` anywhere in the text, so `pending: whatever slice=Paths` passes if `Paths` is allowed; the documented form is `pending: slice=<Slice> op=<Operation>`. `Write-Violation` also prints `::error::Skip gate: ${Test}: $Rule` with `$Rule` containing the raw skip reason; a multi-line reason can put a second `::command` at the start of a line in the Actions log. The reason text comes from test code in the same repository, so this is robustness only.
**Fix:** Match `^pending: slice=(\w+) op=\w+$`, and collapse CR/LF in `$reason` before printing.

### IN-02: Several lint enum checks are case-insensitive and `last_verified` accepts future dates

**File:** `scripts/lint-wiki.ps1:201, 213, 216, 209`
**Issue:** `-notin` is case-insensitive, so `type: Invariant`, `status: STABLE` and `applies_to: V1` pass although the schema lists lower-case values. A `last_verified` date after today yields a negative age and is never flagged.
**Fix:** Use `-cnotin` for the three enums and warn when `$date -gt $today`.

### IN-03: A page counts as indexed when `index.md` links it from a code fence or inline code

**File:** `scripts/lint-wiki.ps1:158`
**Issue:** The index scan runs a regex over the raw file text, so a link in a fenced block or in backticks (an example, a quoted "Index line" from a returns file) marks the page as indexed, while the body scan elsewhere strips code first.
**Fix:** Reuse the fence/inline-code stripping of the body scan before collecting index links.

### IN-04: Comment in `ContractCompletenessTests` contradicts the code

**File:** `tests/SavegameBunker.Acceptance.V1/ContractCompletenessTests.cs:102-130`
**Issue:** The comment says the samples "are internal so xUnit never discovers or runs them", but `SampleLonely`, `SampleTwice` and `SampleFull` are `public`. They are not run only because they are abstract.
**Fix:** Reword the comment ("abstract, so xUnit never runs them") or make the three abstract samples `internal`.

### IN-05: A few assertions pass when the behaviour under test did not happen

**File:** `tests/SavegameBunker.Acceptance/Contracts/StatusContract.cs:104`; `tests/SavegameBunker.Acceptance/Contracts/BackupContract.cs:289-293, 455-479`; `tests/SavegameBunker.Acceptance/Contracts/BackupLayoutContract.cs:247`
**Issue:** BHV-STATUS-004 asserts `comparison.Elapsed is null || comparison.Elapsed >= TimeSpan.Zero`, which holds when no elapsed time is reported. BHV-BACKUP-013 asserts the second archive only when the second backup succeeded, so a failed second backup passes. BHV-BACKUP-022 pre-creates the names for `now` and `now + 1 s`; if the backup takes longer than two seconds on a slow runner, no collision happens and the test still passes. BHV-BACKUP-111 pins "at least 4 reports for 5 MB", which couples the contract to a copy-buffer size that v2 may legitimately change. Each is defensible on its own; together they are places where a regression can go unseen.
**Fix:** Require `Elapsed` to have a value in STATUS-004 (or split the null case into its own test); assert the failure kind explicitly in BACKUP-013's else branch; assert in BACKUP-022 that the name taken differs from the plain name.

### IN-06: Generality without instantiation: `LayoutGenerator.TransientSharingViolation`

**File:** `tests/SavegameBunker.Acceptance/Layouts/LayoutGenerator.cs:81-111`
**Category:** necessity
**Issue:** The generator has no caller outside its own self-tests (`grep` over `Contracts/` and `SavegameBunker.Acceptance.V1/` finds none), and `docs/wiki/concepts/layout-generators.md:51` states that v1 has no retry and the generator exists for a later retry loop. It brings a worker thread, a `CancellationTokenSource` and a `ManualResetEventSlim` (neither disposed) for no current test. This rests on judgment: UD-3 explicitly keeps the locked-file and writer-open generators, but it does not name this one, and the WISHLIST is the stated home for deferred ideas.
**Fix:** Either drop it until a v2 test needs it, or record it against UD-3 and dispose the `CancellationTokenSource` and event when the hold is released.

### IN-07: `check-returns-merged.ps1` compares by substring and by "anywhere in the file"

**File:** `.planning/phases/01-knowledge-capture/check-returns-merged.ps1:149, 157, 194`
**Issue:** An Invariant link ID is verified with `$front.Contains($id)`, so `BHV-RESTORE-04` is satisfied by `BHV-RESTORE-040`. Index lines are accepted anywhere in `index.md`, and log headings anywhere in `log.md`, so a line present in the wrong folder section counts as merged. The script is planning-only and was passed by the mergers, so impact is low.
**Fix:** Match the ID as a whole token (`-match "(?<![\w-])$([regex]::Escape($id))(?![\w-])"`) and, for index lines, restrict the search to the named folder's section.

---

_Reviewed: 2026-12-09_
_Reviewer: Claude (gsd-code-reviewer)_
_Depth: standard_
