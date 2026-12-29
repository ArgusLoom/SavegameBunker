---
phase: "9"
slug: "cutover"
status: draft
threats_open: 0
asvs_level: 1
created: "2026-12-29"
---

# Phase 9 - Security

> Per-phase security contract: threat register, accepted risks, and audit trail. Trust boundaries are defined in each plan's `<threat_model>`.

**Audited state:** commit `38b4080` on `dev/refactoring`. While the audit ran, further files were being changed and
were not committed (`IRestoreEngine.cs` and restore tests: a size note on the restore result). The source change seen
touches no mitigation of this register. No build, no test run and no app start by this audit, and
CI had not run on `38b4080`. Named tests were read, not run.

**Status is draft** because the steps of 09-13 (candidate), 09-14 and 09-15 have not run. Blocking threshold: high.

## Threat Register

ASVS level 1: each mitigation was looked up in the code, the workflow or the named test. T-09-SC stands in every plan
and is listed once. Paths: `Core` = `src/SavegameBunker.Core`, `App` = `src/SavegameBunker.App`,
`release.yml` = `.github/workflows/release.yml`.

| Threat ID | Category | Component | Severity | Disposition | Mitigation found | Status |
|---|---|---|---|---|---|---|
| T-09-01 | Tampering | a damaged v2 archive taken for a v1 backup | high | mitigate | `Core/Restore/RestoreArchiveInspector.cs:316-340` (no folder entry, walk order, two shapes); CRC-32 and length or SHA-256 before the swap, `RestoreEngine.cs:257`; `RestoreStaleManifestTests` (BHV-RESTORE-158) | closed |
| T-09-02 | Tampering | an untrusted manifest steering paths or times | high | mitigate | shape A: `ArchiveInspection.Stale` drops the manifest, the plan comes from validated ZIP names; shape B: every name and length matched first (`LostOnlyItsEmptyFolders`) | closed |
| T-09-43 | Tampering | a v2 archive with a replaced save losing its SHA-256 check | medium | mitigate | walk order and the name's time (`RestoreArchiveInspector.cs`, `IsInWalkOrder`, `HasSaveChangedSince`); CRC-32; `RestoreStaleManifestTests` (BHV-RESTORE-158 refused, 162 what still passes); named to the owner in 09-UAT B6.2, decided there by the agent under delegation | closed |
| T-09-03 | Repudiation | the user not told that the check is weaker | medium | mitigate | `Restore_Prompt_StaleManifest` (`Strings.resx:1123`), added in `RestorePromptText.cs:69` for single and bulk questions; the origin is worded as an example | closed |
| T-09-04 | Information disclosure | a personal path or name in a fixture | medium | mitigate | the manifests of the four `v1-over-v2` archives were read: `Q:/Saves/FixtureGame`, `fixture-game` | closed |
| T-09-05 | Tampering | recovery finishing from a changed staging folder | high | mitigate | `RestoreRecovery.cs:289` calls `CheckStagingAsync` before either move-in; `RestoreRecoveryBehaviorTests` (BHV-RESTORE-160, damaged case) | closed |
| T-09-06 | Tampering | a stale or corrupt archive standing in for the current saves | high | mitigate | `TryReuseAsync`: fitting list (`BackupEngine.cs:297`), SHA-256 of the live files, payload re-read; `ReuseTests` (BHV-BACKUP-359), `RestoreContract` (BHV-RESTORE-161). See note 1 | closed |
| T-09-49 | Spoofing | "backed up" for saves that no archive holds | high | mitigate | `StatusEngine.cs:237,269` use `ReadFittingManifestAsync`; `StatusEngineTests` (BHV-STATUS-152) | closed |
| T-09-07 | Repudiation | wiki sources naming commits lost at the merge | low | mitigate | every commit hash cited in tracked text outside `.planning/` is an ancestor of the tag `v1.0.2` | closed |
| T-09-08 | Tampering | an upgrade overwriting `games.json` | high | mitigate | `release.yml:152` demands exactly the exe, `:243` refuses any games list; the App project copies none | closed |
| T-09-09 | Information disclosure | symbols or doc files with build paths | medium | mitigate | `release.yml:147` `DebugType=none`; `PublishDocumentationFiles=false`; the packed exe of `b5abc31` holds no symbol path in either own assembly | closed |
| T-09-10 | Elevation of privilege | the exe asking for more rights | low | mitigate | `App/app.manifest:8` `asInvoker`, referenced by the project | closed |
| T-09-44 | Tampering | a test start overwriting the owner's data folder | medium | mitigate | the start rule is in the verify command of 09-04-PLAN (rename aside, exit 5, `finally`, exit 4); no folder is left aside now. The 09-04 runs themselves left no listing to re-check | closed |
| T-09-11 | Elevation of privilege | `pip install` with a write token in reach | high | mitigate | `guide` and `package` have `contents: read` and no persisted credentials; only `release` has `contents: write` and runs no build code | closed |
| T-09-12 | Tampering | a poisoned cache entering the exe | high | mitigate | no cache step in `guide` or `package`; named image `ubuntu-24.04` | closed |
| T-09-13 | Tampering | script injection through a ref name or output | medium | mitigate | no `${{ }}` inside any `run:` block of the four workflows; values pass through `env:`; the tag pattern and the version equality check stand | closed |
| T-09-14 | Spoofing | a dry run publishing by accident | high | mitigate | `release` has `if: github.ref_type == 'tag'` (`release.yml:332`), `attest` and `pages` need it; runs 23 and 24 skipped all three | closed |
| T-09-15 | Information disclosure | a personal path in notes, notices or symbols | medium | mitigate | `DebugType=none`; the generated notes and notices of `b5abc31` were searched, no hit beyond third-party authors | closed |
| T-09-16 | Repudiation | a component shipping without its notice | medium | mitigate | versions from `project.assets.json`; a missing license file ends the job (`release.yml:207`) | closed |
| T-09-17 | Repudiation | a guarantee lost or invented while folding text | medium | mitigate | tables "Where each old v2.0 block went" and "Check list" in 09-06-SUMMARY; the 30 tests named for the guarantees in 09-UAT exist | closed |
| T-09-18 | Information disclosure | a personal path or name in an example | low | mitigate | `SPEC.md` paths are variables or neutral drive letters | closed |
| T-09-19 | Repudiation | a known limit missing or a removed one still claimed | medium | mitigate | the greps of 09-07 pass on the present `SPEC.md`. See note 2 | closed |
| T-09-20 | Information disclosure | the reference machine identifying the owner | medium | mitigate | generic wording (`SPEC.md:729`); confirmed by the owner (09-UAT B3) | closed |
| T-09-21 | Spoofing | a reproducibility claim that cannot be kept | medium | mitigate | `SPEC.md:33`, `README.md`, `docs/DECISIONS.md`: the exe, same CI image, same SDK | closed |
| T-09-22 | Information disclosure | a personal path or name in the screenshot | medium | mitigate | both pictures looked at (invented games, `S:` drive), no text chunk. The owner's look (09-UAT A7) is pending | closed |
| T-09-23 | Tampering | the capture running on the owner's games list | high | mitigate | the pictures show the invented list; `TestResults/09-08-data-before.txt` equals `-after.txt` | closed |
| T-09-24 | Repudiation | a decision changing silently with its marker | low | mitigate | the word diff of `bbb849a` removes only the markers | closed |
| T-09-45 | Tampering | the screenshot start changing the owner's settings | medium | mitigate | as T-09-23 | closed |
| T-09-25 | Tampering | a wrong restore or recovery instruction | medium | mitigate | guide text matches `SPEC.md` section 4 and the app's strings. The owner re-run is missing: the failed restore (A3) is pending and the recovery is in no step of part A. See note 3 | open (non-blocking) |
| T-09-26 | Information disclosure | a personal path or name in a guide example | low | mitigate | no user path in `docs/userguide` | closed |
| T-09-27 | Tampering | a warning or step missing in German | medium | mitigate | heading, table, note and numbered-step counts are equal in all ten page pairs. The owner's look (A8) is pending | closed |
| T-09-28 | Tampering | a v2 test disappearing with v1 | medium | mitigate | the removals of `e85e206` outside the v1 project are v1-only facts, listed in 09-11-SUMMARY; `TestResults/09-11-gate.txt`: 356 of 359 `_V2` pass. The floor of 359 was in the plan's gate; CI demands 1 | closed |
| T-09-29 | Repudiation | v1 citations losing their source | medium | mitigate | ruleset "Protect release tags" is active (deletion, update, non-fast-forward; one bypass actor); `scripts/lint-wiki.ps1:205` checks the citations | closed |
| T-09-30 | Denial of service | the release workflow needing the deleted folder | high | mitigate | no `legacy` in `.github`, the solution or the props files; dry runs 23 and 24 green after the deletion | closed |
| T-09-31 | Tampering | a test restore replacing real saves | high | mitigate | both saved games lists hold three invented games with all folders in scratch | closed |
| T-09-32 | Spoofing | a zip that is not the released one | low | mitigate | checksums verified again by this audit, for the dry-run zip and for a fresh 1.0.2 download | closed |
| T-09-33 | Repudiation | an agent filling in an owner result | high | mitigate | at `e8db355` no result or answer was filled; all eight `result:` lines are still pending | closed |
| T-09-34 | Elevation of privilege | history or `main` changed before the owner's OK | high | mitigate | `origin/main` is `efa08d1`; no `v2*` tag on origin | closed |
| T-09-46 | Tampering | the upgrade run overwriting the owner's data folder | medium | mitigate | the listings of both upgrade runs (`09-12`, `09-12c`) are equal before and after | closed |
| T-09-35 | Repudiation | an agent answering for the owner | high | mitigate | part B is recorded with words and date, and says where the agent decided by delegation; part A has not been asked | pending: step not run |
| T-09-36 | Tampering | candidate files differing from the tested ones | high | mitigate | no candidate branch yet | pending: step not run |
| T-09-37 | Denial of service | history lost while condensing | medium | mitigate | no candidate branch yet | pending: step not run |
| T-09-47 | Repudiation | the released exe holding a change the owner never tried | high | mitigate | dry run and upgrade run are of `b5abc31`; the source has changed since, so both have to be repeated | pending: step not run |
| T-09-38 | Elevation of privilege | a push to `main` without the owner's OK | high | mitigate | - | pending: step not run |
| T-09-39 | Tampering | `main` moved since the candidate was built | medium | mitigate | - | pending: step not run |
| T-09-50 | Tampering | a fault of the build on `main` found after the tag | high | mitigate | - | pending: step not run |
| T-09-51 | Tampering | the upgrade run changing the owner's data folder | medium | mitigate | - | pending: step not run |
| T-09-40 | Spoofing | a release built from another commit | high | mitigate | - | pending: step not run |
| T-09-41 | Tampering | a published zip that is not the built one | medium | mitigate | checksum and attestation steps exist in `release.yml`; not yet run for a tag | pending: step not run |
| T-09-42 | Elevation of privilege | an agent tagging or releasing | high | mitigate | - | pending: step not run |
| T-09-48 | Tampering | the start of the downloaded exe changing the owner's data folder | medium | mitigate | - | pending: step not run |
| T-09-SC | Tampering | package installs | high | mitigate | no package added: the App has its two shipped ones (`ShippedPackageTests.cs:19`), `zensical==0.1.1` stays pinned and runs without write access | closed (09-01 to 09-12); pending: step not run (09-13 to 09-15) |

### Notes

1. **T-09-06 was not met until `38b4080`.** Before that commit the reuse decision read the list without the fit check,
   so a v1 backup with a stale list whose files equalled the saves was answered as "Already backed up" and taken as the
   safety copy. BHV-BACKUP-359 passed anyway, because its archive differed in content. No save was at risk (the
   content was proven by SHA-256). The fix and the sharper tests are committed; they have to pass the gate and CI. This
   also holds for every boundary tree of the history, which is not released.
2. **T-09-19, residual.** `SPEC.md` ("Too large to restore") says a large backup is never refused. A list of files over
   64 MiB (`Manifest.MaxBytes`, several hundred thousand files) fails verification. It is in
   `docs/wiki/concepts/accepted-gaps.md` and not in `SPEC.md` (code review IN-01).
3. **T-09-25, to close it:** add an interrupted-restore step (UIA-056) to part A and answer it with A3, or record that
   the owner accepts the walk of 07-UAT in its place.

## Public release checks

**Token permissions.** Workflow default `contents: read`.

| Job | Permissions |
|---|---|
| test, guide, package | `contents: read` |
| release | `contents: write`; checks out and builds nothing |
| attest | `contents: read`, `attestations: write`, `id-token: write` |
| pages (build / deploy) | `contents: read` / `pages: write`, `id-token: write` |

**Pinned actions.** All eight external actions are pinned by full commit hash, and each hash matches the tag named in
its comment (`git ls-remote`, 2026-12-29).

**Input in scripts.** No expression is expanded inside a script body.

**A run without a tag publishes nothing.** Holds for `release.yml`: see T-09-14. The releases page shows 1.0.0 to 1.0.2
only. A dispatch on a tag publishes by design. `pages.yml` can also be dispatched on its own.

**The packed download** (zip of `b5abc31`, 47 entries): `SavegameBunker.exe`, `LICENSE.txt`,
`THIRD-PARTY-NOTICES.txt`, `help/en`, `help/de`. No games list, settings, log or symbol file. No user path or build
path in the two own assemblies inside the exe.

**Private values in tracked files outside `.planning/`.** No secret or key. Mail addresses only in third-party notices
and as `example.com` test data. Commit authors use no-reply addresses. The two screenshots and the ten pictures of
`docs/ui-spec/` carry no personal metadata and show invented games and neutral paths (`titlebar-icon.png` has date
stamps only). One name: see O-1.

## Observations outside the register

No SUMMARY of 09-01 to 09-12 has a threat-flag section, so there is no unregistered flag from the executor. These came
up during the release checks. None counts toward `threats_open`.

| ID | Severity | Finding | Suggested action |
|---|---|---|---|
| O-1 | low | The name of the owner's Windows profile folder stands in `tests/SavegameBunker.Acceptance/Contracts/PathsContract.cs:591` and `docs/wiki/log.md:592` (08-SECURITY T-08-31 took it for a made-up name). It is not on `main` or in `v1.0.2`. It is also in all six boundary trees of history option C, so a fix at the tip does not keep it off `main` | Replace with a made-up name before the candidate is built, and decide whether the boundary trees get the same change or the name is accepted |
| O-2 | low | The offline help loads web fonts from Google: all 20 pages of the packed guide reference `fonts.googleapis.com`. 1.0.2 does the same | Turn off the theme's web fonts in both `zensical.toml`, or say so in the README |
| O-3 | info | `pip install zensical==0.1.1` pins no dependency and no hash. The job is read-only, but its pages and scripts go into the zip and are attested | Pin with a hashed requirements file in a later version |
| O-4 | info | A dispatch on an existing tag rebuilds and replaces the published files (`gh release upload --clobber`) | Accept, or note it in the release steps |

## Accepted Risks Log

| Risk ID | Threat Ref | Rationale | Accepted By | Date |
|---|---|---|---|---|
| - | - | No threat of this phase has the disposition accept or transfer. | - | - |

## Security Audit Trail

| Audit Date | Threats Total | Closed | Open blocking | Open non-blocking | Pending | Run By |
|---|---|---|---|---|---|---|
| 2026-12-29 | 52 | 39 | 0 | 1 | 12 | gsd-security-auditor, level 1 |

## Sign-Off

- [x] All threats have a disposition (mitigate / accept / transfer)
- [x] Accepted risks documented in Accepted Risks Log
- [x] `threats_open: 0` confirmed for the steps that have run
- [ ] T-09-25 closed or accepted
- [ ] Pending threats of 09-13 to 09-15 verified after their steps
