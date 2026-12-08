---
phase: 01-knowledge-capture
plan: 07
subsystem: testing
tags: [fixtures, zip, sha256, acceptance-suite, wiki, gitattributes]

requires:
  - phase: 01-knowledge-capture
    provides: ".gitattributes fixture protection (*.zip binary, Fixtures/** -text) from plan 01-01; Acceptance project and wiki lint"
provides:
  - "tests/SavegameBunker.FixtureGen: one-shot generator using only v1's public BackupService overloads (not in the solution, no InternalsVisibleTo)"
  - "Static corpus under tests/SavegameBunker.Acceptance/Fixtures: 6 v1-written archives, 4 crafted archives, 5 catalogs, fixtures.sha256 (15 entries), README.md provenance"
  - "FixtureIntegrityTests: hash manifest, NFC/NFD byte-vs-FormC, hostile names, case pair, zero entries, all by entry name only"
  - "docs/wiki/concepts/fixture-corpus.md and returns/01-07-returns.md for the wave-3 merger (01-08)"
affects: [01-08, 01-10, 01-13, 01-14, 01-09, 01-16]

actuals:
  tokens: 7000
  tasks: 2
  commits: 2
plan_head_before: 97be3a625a9cd2ec1ea9c26b95f72ed15790a1f5
plan_head_after: 839961d7bc5d800a91124d2b787b8bd3e8486aff

tech-stack:
  added: []
  patterns:
    - "Static corpus hashed by a manifest the test project copies to its output and re-verifies every run"
    - "Generator tool refuses a non-empty output folder, so a second run cannot silently replace pinned bytes"

key-files:
  created:
    - tests/SavegameBunker.FixtureGen/SavegameBunker.FixtureGen.csproj
    - tests/SavegameBunker.FixtureGen/Program.cs
    - tests/SavegameBunker.Acceptance/Fixtures/fixtures.sha256
    - tests/SavegameBunker.Acceptance/Fixtures/README.md
    - tests/SavegameBunker.Acceptance/Fixtures/archives/v1/ (plain, partial, pre-restore, collision-a, collision-b, renamed-by-user)
    - tests/SavegameBunker.Acceptance/Fixtures/archives/crafted/ (case-pair, nfc-nfd, hostile-names, empty)
    - tests/SavegameBunker.Acceptance/Fixtures/catalogs/ (comments, trailing-commas, forward-slashes, malformed, empty-games)
    - tests/SavegameBunker.Acceptance/FixtureIntegrity/FixtureIntegrityTests.cs
    - docs/wiki/concepts/fixture-corpus.md
    - .planning/phases/01-knowledge-capture/returns/01-07-returns.md
  modified:
    - tests/SavegameBunker.Acceptance/SavegameBunker.Acceptance.csproj

key-decisions:
  - "The corpus was generated once against v1.0.2 code (src differs from the tag only by one InternalsVisibleTo line); the README records the tag commit and the generation HEAD"
  - "Catalog fixtures are UTF-8 without BOM with LF endings regardless of the generator source's endings, so the manifest hash is machine-independent"
  - "The ancestor check (.gitattributes commit before first fixture commit) stays a verify-time git command, not a unit test, because a shallow CI checkout has no history to walk"

requirements-completed: [KNOW-07]

coverage:
  - id: D1
    description: "v1-written archives (plain, partial, pre-restore, same-second collision pair, user-renamed copy) exist as fixtures, produced by v1's public BackupService only"
    requirement: "KNOW-07"
    verification:
      - kind: integration
        ref: "dotnet build tests/SavegameBunker.FixtureGen -c Release -warnaserror (0 warnings); generator run output; fixtures.sha256 lists all six; README records v1 names (2026-12-08_100341[-partial|-pre-restore].zip, _100342.zip, _100342-1.zip)"
        status: pass
    human_judgment: false
  - id: D2
    description: "Crafted archives (case pair, NFC/NFD pair, six hostile names, zero entries) and five catalogs exist and are listed in the manifest"
    requirement: "KNOW-07"
    verification:
      - kind: unit
        ref: "tests/SavegameBunker.Acceptance FixtureIntegrityTests (6 passed): hostile names exactly six, case pair equal under OrdinalIgnoreCase, empty.zip zero entries, empty archive and empty catalog listed"
        status: pass
    human_judgment: false
  - id: D3
    description: "Every fixture hashes to fixtures.sha256 and no unlisted file exists; NFC and NFD names differ as UTF-8 bytes and are equal after FormC"
    requirement: "KNOW-07"
    verification:
      - kind: unit
        ref: "FixtureIntegrityTests.Every_listed_file_matches_its_hash_and_no_unlisted_file_exists; ..._nfc_and_nfd_entry_names_differ_as_utf8_bytes_and_are_equal_once_normalized"
        status: pass
    human_judgment: false
  - id: D4
    description: "The .gitattributes -text commit (baf771c) is an ancestor of the first fixture commit (9b57a7a); fixture bytes survive git add unchanged (git ls-files --eol shows attr/-text)"
    requirement: "KNOW-07"
    verification:
      - kind: other
        ref: "git merge-base --is-ancestor baf771c 9b57a7a exits 0; git ls-files --eol on Fixtures"
        status: pass
    human_judgment: false
  - id: D5
    description: "The corpus page names each fixture, how it was made and what it proves; wiki lint has 0 errors with -AllowUnindexed"
    requirement: "KNOW-07"
    verification:
      - kind: other
        ref: "pwsh scripts/lint-wiki.ps1 -AllowUnindexed -> Wiki lint: 0 error(s), 85 warning(s); the only fixture-corpus warning is 'not linked from index.md' (merger 01-08 owns the index line)"
        status: pass
    human_judgment: false

duration: 17min
completed: 2026-12-08
status: complete
---

# Phase 1 Plan 07: Fixture corpus Summary

**Static fixture corpus written once by v1's own BackupService plus crafted case/NFC-NFD/hostile/empty archives and five catalogs, pinned by a SHA-256 manifest and verified without extraction on every run**

## Performance

- **Duration:** ~17 min
- **Started:** 2026-12-08T08:50Z (approximate; start time was not captured)
- **Completed:** 2026-12-08T09:07Z
- **Tasks:** 2
- **Files modified:** 33 (32 created including 15 fixtures, 1 modified)

## Accomplishments

- `SavegameBunker.FixtureGen` produced `archives/v1` through the public `BackupService.Backup` overloads: bare, `-partial` (one file held with `FileShare.None`, v1 named it itself), `-pre-restore` (suffix overload), a genuine same-second collision pair (`..._100342.zip` and `..._100342-1.zip`) and a user-renamed copy. The tool aborts if v1 does not name the held-file backup `-partial`, or if it cannot get a same-second pair within ten tries.
- Crafted archives v1 cannot write on NTFS exist: `Save.dat`/`save.dat`, `café.sav` NFC and NFD with the UTF-8 flag, `CON`, `a.`, `a `, `C:x`, `..\x`, `a:b`, and a zero-entry archive (22 bytes). .NET reads the hostile names back raw, so the six-name assertion is exact.
- Six integrity tests pass in 131 ms and the whole Acceptance suite is 51 passed, 3 skipped (the existing probe skips), 0 failed.
- The commit order is provable: `baf771c` (the `Fixtures/** -text` rule) is an ancestor of `9b57a7a` (first fixture commit), and `git ls-files --eol` shows `attr/-text` on every fixture, so git did not touch a byte.

## Task Commits

1. **Task 1: FixtureGen tool and the committed corpus** - `9b57a7a` (feat)
2. **Task 2: Fixture integrity tests, commit-order check and the corpus page** - `839961d` (test)

**Plan metadata:** committed separately (docs: complete plan)

## Files Created/Modified

- `tests/SavegameBunker.FixtureGen/` - generator project (outside the solution) and `Program.cs`
- `tests/SavegameBunker.Acceptance/Fixtures/` - 15 hashed fixtures, `fixtures.sha256`, `README.md`
- `tests/SavegameBunker.Acceptance/SavegameBunker.Acceptance.csproj` - `<None Include="Fixtures\**" CopyToOutputDirectory="PreserveNewest" />`
- `tests/SavegameBunker.Acceptance/FixtureIntegrity/FixtureIntegrityTests.cs` - six infrastructure tests
- `docs/wiki/concepts/fixture-corpus.md` - corpus table, provenance, change rule
- `.planning/phases/01-knowledge-capture/returns/01-07-returns.md` - Index line and `create | fixture corpus` log entry

## Decisions Made

- v1 provenance: the generator ran at `dev/refactoring` `97be3a6`, whose `src/` equals tag `v1.0.2` (`1b2fc37`) apart from one `InternalsVisibleTo` line. Both commits are in `Fixtures/README.md`.
- Catalogs are written UTF-8 without BOM and LF, independent of the generator's source endings.
- The `.gitattributes`-before-fixture ancestor check is a git command in the plan's verify, not a test: it needs full history, which a shallow CI clone lacks.
- All v1 archives share one save folder, so `plain`, `pre-restore`, `renamed-by-user` and both collision archives are byte-identical (same SHA-256); only `partial.zip` differs. The distinguishing facts are the v1 file names, recorded in the README, not the bytes.

## Deviations from Plan

### Auto-fixed Issues

**1. [Rule 3 - Blocking] WPF projects drop System.IO and System.Threading from implicit usings**
- **Found during:** Task 1 (first FixtureGen build, 64 errors `CS0103: Path/File/Directory`)
- **Issue:** `UseWPF` with `ImplicitUsings` omits those namespaces, so `Program.cs` did not compile.
- **Fix:** Added explicit `using System.IO;` and `using System.Threading;`.
- **Files modified:** `tests/SavegameBunker.FixtureGen/Program.cs`
- **Verification:** `dotnet build tests/SavegameBunker.FixtureGen -c Release -warnaserror` prints 0 warnings, 0 errors.
- **Committed in:** `9b57a7a`

**2. [Rule 2 - Missing critical] Citations in the corpus page need full repository paths**
- **Found during:** Task 2 (lint warned `names a file that does not exist at tag v1.0.2` for `BackupService.cs@v1.0.2` in table cells)
- **Fix:** Table citations use `src/SavegameBunker/Services/BackupService.cs#L..@v1.0.2` and `src/SavegameBunker/Models/BackupArchive.cs#L..@v1.0.2`.
- **Files modified:** `docs/wiki/concepts/fixture-corpus.md`
- **Verification:** the only remaining warning for the page is `not linked from index.md`.
- **Committed in:** `839961d`

---

**Total deviations:** 2 auto-fixed (1 blocking, 1 missing-critical)
**Impact on plan:** None on deliverables.

## Issues Encountered

- `Fixtures/README.md` is generated by the tool with the date and runtime; the SDK and v1 commit lines were added by hand afterwards, because the tool takes one argument and cannot know the git commit. The README is excluded from the manifest.

## Known Stubs

None.

## Threat Flags

None. T-01-17 (hostile archive) is mitigated: `grep -cE 'ExtractToDirectory|ExtractToFile'` on the integrity tests prints 0 and no test opens an entry stream. T-01-18 (corpus bytes) is mitigated by the manifest test and the ancestor check. T-01-SC: FixtureGen adds no package.

## User Setup Required

None - no external service configuration required.

## Next Phase Readiness

- Port plans (01-09 catalogs, 01-10/01-13 backup, 01-14 restore, 01-16) can read fixtures from `AppContext.BaseDirectory/Fixtures/...` in the Acceptance output.
- Plan 01-08 (merger for wave 3) applies `returns/01-07-returns.md`: Index line `concepts/fixture-corpus.md` and the `create | fixture corpus` log entry.
- Nothing may re-run FixtureGen into `Fixtures/`; the tool refuses a non-empty folder.

## Self-Check: PASSED

- All created files exist on disk (FixtureGen csproj and Program.cs, 15 fixtures, manifest, README, integrity tests, corpus page, returns file); commits `9b57a7a` and `839961d` are ancestors of HEAD.
- Acceptance criteria re-run: `grep -c FixtureGen SavegameBunker.sln` 0; IVT line for FixtureGen 0; manifest has 15 lines; `git check-attr binary` on `plain.zip` prints `binary: set`; `ExtractToDirectory|ExtractToFile` count 0; lint prints `Wiki lint: 0 error(s)`.
- Plan verification: FixtureIntegrity tests 6/6 passed, ancestor check exit 0.

---
*Phase: 01-knowledge-capture*
*Completed: 2026-12-08*
