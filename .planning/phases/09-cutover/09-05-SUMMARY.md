---
phase: 09-cutover
plan: 05
subsystem: infra
tags: [release, github-actions, changelog, licenses, dry-run, reproducible-build]

requires:
  - phase: 09-cutover
    provides: the v2 App project publishing one file, SavegameBunker.exe, and LF in every checkout (09-04)
provides:
  - the 2.0.0 release notes in CHANGELOG.md, with upgrade, downgrade and limits
  - build/notices/header.txt and build/notices/dotnet-wpf.txt, assembled into THIRD-PARTY-NOTICES.txt by the workflow
  - release.yml in six jobs; a dispatch on a branch is a dry run that publishes nothing
  - one green dry run on dev/refactoring of the final workflow and notes (run 18)
affects: [09-06 and 09-07 (SPEC still says the v2 build carries no offline guide), 09-09 and 09-10 (the guide in the download is still v1's text), 09-12 (starts the exe and rebuilds it), 09-13 (final release date), 09-15 (first run of release, attest and pages)]

actuals:
  tokens: 31292
  basis: touched
  tasks: 3
  commits: 4
commits: 4
plan_head_before: fc05f69c945f5238967b5c15f7a94ea00d0a1450
plan_head_after: dadb9520e7f156f5b954a2d664eaab49e4cacec2

tech-stack:
  added: []
  patterns:
    - "Jobs that run third-party build code hold contents: read; the one job with write access downloads files and builds nothing"
    - "Version and date reach run scripts through env:, never by expression inside the script text"

key-files:
  created:
    - build/notices/header.txt
    - build/notices/dotnet-wpf.txt
  modified:
    - .github/workflows/release.yml
    - CHANGELOG.md

key-decisions:
  - "The release build no longer runs dotnet build of the solution before the publish; test.yml covers it and nothing of an earlier step can enter the exe"
  - "The WPF-UI.Abstractions version comes from project.assets.json, because the project file does not name that transitive package"
  - "The dotnet/wpf notices are those of tag v10.0.16, the runtime patch of the SDK used here and on the runner"

requirements-completed: [REL-02, REL-03]

coverage:
  - id: D1
    description: "The 2.0.0 release notes say what is new, how to upgrade, how to go back to 1.0.2 and what that loses, and the limits"
    requirement: REL-03
    verification:
      - kind: other
        ref: "Task 1 verify command of 09-05-PLAN.md (exit 0, wiki lint 0 errors)"
        status: pass
    human_judgment: true
    rationale: "The wording for players and the release date are the owner's (09-13)"
  - id: D2
    description: "THIRD-PARTY-NOTICES.txt holds the head, the unchanged license and notice files of the five packages in the built versions, and the notices of dotnet/wpf"
    verification:
      - kind: other
        ref: "Every source file found byte for byte in the file of run 17; component headers and versions read again in run 18"
        status: pass
    human_judgment: true
    rationale: "Whether links are legally enough for the Microsoft licenses is not settled (D-06)"
  - id: D3
    description: "release.yml builds v2, serialises runs per ref, keeps write access away from third-party code and uses no cache for the download"
    requirement: REL-02
    verification:
      - kind: other
        ref: "Task 2 verify command of 09-05-PLAN.md (jobs ok, greps, CiWorkflowTests 14 passed)"
        status: pass
    human_judgment: false
  - id: D4
    description: "A dispatch on the branch tests, packs and uploads the whole download and publishes nothing"
    requirement: REL-02
    verification:
      - kind: e2e
        ref: "release.yml run 18 (id 52391967896) with the Task 3 verify command, exit 0"
        status: pass
    human_judgment: false
  - id: D5
    description: "The publishing jobs (release, attest, pages) create or update the release on a tag"
    requirement: REL-03
    verification: []
    human_judgment: true
    rationale: "Never run: they run for a tag only. 09-15 checks what the owner's tag publishes"

duration: 42min
completed: 2026-12-28
status: complete
---

# Phase 9 Plan 05: release pipeline for v2 and dry run Summary

**`release.yml` now builds the v2 download with help, license and notices, and a dispatch on `dev/refactoring` ran it green without publishing anything.**

## Performance

- **Duration:** about 42 min, most of it waiting for GitHub
- **Completed:** 2026-12-28T21:53Z
- **Tasks:** 3
- **Files:** 4

## Accomplishments

- `[2.0.0]` section, dated 2026-12-28 (the owner sets the final date in 09-13).
- Jobs `test`, `guide`, `package`, `release`, `attest`, `pages`. `package` runs on `ubuntu-24.04` and restores no cache.
- Deterministic zip: commit time on every file, names sorted bytewise, no extra attributes.

## Task Commits

1. **Task 1: release notes and notices** - `772f6ba` (docs)
2. **Task 2: release.yml** - `6b00936` (build)
3. **Task 3: dry run** - `fcd7267` (docs), `dadb952` (build), both from reading the output of the first run

## Dry runs

Both pushes were ordinary pushes of `dev/refactoring`. CI (test and wiki lint) was green on each pushed commit before the dispatch.

| Run | Id | Commit | Result |
|-----|----|--------|--------|
| 17 | 52389599860 | `6b00936` | green; release, attest, pages skipped |
| 18 | 52391967896 | `dadb952` | green; release, attest, pages skipped |

Run 18, the one that counts:

- .NET SDK 10.0.405, runner image ubuntu24 20261129.29.1, runtime packs 10.0.16.
- SHA-256 of the zip: `64be08618c3479072ffecc3fdf6c55a6226051531b78552220bb3b7d86a8a544` (63,047,913 bytes).
- SHA-256 of the exe: `7f64043f22934cb2bcd2a5f869b38bfc897d64a1efe1969406380fddc11ca75a` (68,289,644 bytes). It holds the `asInvoker` manifest.
- 45 zip entries: the exe, `LICENSE.txt`, `THIRD-PARTY-NOTICES.txt`, 21 help files each for `en` and `de`; no `games.json`, no `404.html`.
- Notices: WPF-UI 4.3.0, WPF-UI.Abstractions 4.3.0, CommunityToolkit.Mvvm 8.4.2, both runtime packs 10.0.16, then dotnet/wpf.
- The `package` log shows no cache restore.

The exe was not started (09-12).

## Verification

- Task 1 verify command: exit 0. `build/notices/dotnet-wpf.txt` in the commit is byte-identical to the download. Both license links in `header.txt` answered 200.
- `gh release view v1.0.2 --json assets`: `SavegameBunker-v1.0.2-win-x64.zip` (62,604,625 bytes) and `SavegameBunker-v1.0.2-win-x64.zip.sha256` (99 bytes).
- Task 2 verify command: `jobs ok`, all greps passed, `CiWorkflowTests` 14 passed, 0 failed. Repeated after the commit and after `dadb952`. Each `run:` script also passed `bash -n` and holds no `${{`.
- Task 3 verify command: exit 0, `zip ok 64be0861...`.
- `gh release view v2.0.0`: `release not found`. `v1.0.2` is still Latest. No `v2*` tag on origin.
- Not run: the App tests and the whole suite locally (no App or Core file changed; CI ran the whole suite on both pushed commits).

## Deviations from Plan

**1. [Rule 1 - Bug] The notes step printed an awk warning**
- **Found during:** Task 3, log of run 17
- **Issue:** `VERSION_RE` passed `\.` as an awk assignment, which awk reads as `.` with a warning. The line came from the old workflow.
- **Fix:** `[.]`. Commit `dadb952`.

**2. One sentence of the release notes reworded after reading the notes of run 17**
- The status fix was hard to read, and two items were badly wrapped. Commit `fcd7267`; run 18 has the final text.

**3. [Rule 2] Small additions so a repeated run works**
- Both uploads have `overwrite: true`, because a rerun of a job would fail on the existing artifact name.
- `release-binaries` is kept 7 days instead of 1 and also carries `notes.md`, because the release job no longer makes the files itself.
- In the update path the files are uploaded before the release leaves the draft state.
- The version step no longer ends silently when the CHANGELOG section is missing; it prints its `::error::` line.

**4. Left out of the release notes**
- No claim that 1.0.2 read unreadable subfolders as empty: that defect was suspected, and v1 was never tested for it (OD17).

**Total deviations:** 4. No scope change.

## Open points

- `release`, `attest` and `pages` have never run in their new form. In particular the release job without a checkout (`GH_REPO`) and `gh release upload --clobber` are proven only by reading.
- `SPEC.md` still says that the v2 build carries no offline guide. The download now does. For 09-07.
- The guide inside the download still describes v1 until 09-09 and 09-10.
- WPF-UI's notices file names the Segoe icon font with a restrictive text. It is copied unchanged; research found that `Wpf.Ui.dll` does not embed that font.
- A later runtime patch on the runner changes the package texts automatically, but not the tag named for the dotnet/wpf notices.

## Self-Check: PASSED
