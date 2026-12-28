---
phase: 09-cutover
plan: 06
subsystem: docs
tags: [spec, documentation, v2, cutover]

requires:
  - phase: 09-cutover
    provides: the SPEC text on stale-manifest v1 backups (09-02, 09-03) and the v2 release pipeline (09-05)
provides:
  - SPEC.md from Purpose to Backup destination as one text that describes version 2
  - headings "Scope", "Settings and the log" and "One copy per user", with the two scope links repointed
affects: [09-07 (second half of SPEC.md, known limits, offline guide statement)]

actuals:
  tokens: 16000
  tasks: 2
  commits: 4
commits: 4
plan_head_before: 87ef6a3d83c46d6a78f349706fe094d4707d586d
plan_head_after: 4a91304e9b141ac25ec62428d24e5a7d207e6b04

tech-stack:
  added: []
  patterns: []

key-files:
  created: []
  modified:
    - SPEC.md
    - docs/wiki/invariants/no-registry.md
    - docs/wiki/log.md

key-decisions:
  - "Where a v1 or v2.0 sentence and the code disagreed and no decision covered it, SPEC.md now describes the code; the cases are listed for the owner"
  - "The stale-list status rules stay in section 4, where 09-02 and 09-03 put them; section 2 refers to them"

requirements-completed: []

coverage:
  - id: D1
    description: "SPEC.md from Purpose to the catalog features describes version 2 in one text"
    requirement: "REL-01"
    verification:
      - kind: other
        ref: "Task 1 verify command of 09-06-PLAN.md (quoted lines, headings, planning ids, scripts/lint-wiki.ps1)"
        status: pass
    human_judgment: true
    rationale: "The command checks form only. Whether no guarantee was dropped or added needs a reader; the table below is the aid."
  - id: D2
    description: "SPEC.md status, backup and backup destination sections describe version 2 in one text"
    requirement: "REL-01"
    verification:
      - kind: other
        ref: "Task 2 verify command of 09-06-PLAN.md (quoted lines, planning ids, planner default, manifest.json, scripts/lint-wiki.ps1)"
        status: pass
    human_judgment: true
    rationale: "Same as D1, and nine places where the old text and the code disagreed wait for the owner."

duration: 12min
completed: 2026-12-28
status: complete
---

# Phase 9 Plan 06: First half of SPEC.md describes version 2 Summary

**SPEC.md from Purpose to Backup destination is one version 2 text: the blocks that started with v2.0
are folded in, the v1 sentences they replaced are gone, and no planning id or assumption marker is left
there.**

## Task commits

| Task | Commit | Subject |
|---|---|---|
| 1 | `5bc0bb5` | docs(09-06): describe version 2 in the first half of the specification |
| 2 | `ebd8a94` | docs(09-06): describe version 2 status, backup and backup destination |
| 2 | `ed4021d` | docs(09-06): rewrap one line of the backup destination |
| 2 | `4a91304` | docs(09-06): rewrap the overlapping folders paragraph |

`git diff --name-only 87ef6a3..HEAD` after the last task commit lists `SPEC.md`,
`docs/wiki/invariants/no-registry.md` and `docs/wiki/log.md`. No file under `src/` or `tests/`.

## Verification

| Check | Result |
|---|---|
| Task 1 verify command | exit 0, `Wiki lint: 0 error(s), 0 warning(s).` (run again after task 2: still ok) |
| Task 2 verify command | exit 0, `Wiki lint: 0 error(s), 0 warning(s).` |
| Lines over 110 characters before "4. Restore", tables aside | none |
| Links to `#scope-v1` outside `.planning/` | none left |
| `dotnet build`, `dotnet test` | not run: the dispatch forbids them for this plan |

## Where each old v2.0 block went

| Old block | Rules now in |
|---|---|
| Writer rules (under "Data Model") | Same place, "The app rewrites the catalog only when that cannot lose a hand edit" and its six bullets: changed file, `.bak`, unknown fields, damaged entries, malformed catalog, link and read-only; then "Documented limit" |
| Reopen (under "Which catalog is loaded") | Same section, last paragraph |
| `settings.json` and the log | "Settings and the log": three entries, no catalog choice, five bullets (optional, invalid, unknown and atomic, no comments, slow, unwritable), log paragraph |
| Missing or unreachable folder | "Catalog bootstrap", last paragraph: missing or unreachable, time limit, 4 MiB |
| "One copy per user (v2.0)" | "One copy per user" |
| Status reads the manifest | Section 2, "What is compared", "Proof by content", "Backups without a list" |
| Manifest, content verification, skip-if-unchanged | Section 3: Manifest paragraph; bullets "Writing" (staging, sweep), "Verification by content", "Unchanged means no new archive" (with OneDrive and "Back up anyway"); paragraphs "Safety copies and v1 names" and "Partial archives"; relocation moved to "Backup destination" |
| Overlapping folders are refused | "Backup destination", "Overlapping folders are refused", with the two notice actions from the next block |
| Changing the backup folder | "Backup destination", "Changing the backup folder" and the two paragraphs after it |

## Check list, item by item

| Item | Sentence |
|---|---|
| Same-volume backups without warning | "Backup destination": "it never warns about the volume of the chosen folder ... never blocks a folder for the volume it is on"; also section 3 "Where to" |
| Three folders may not contain one another | "Overlapping folders are refused" |
| Volume type never a rule | "volume type is never a rule"; `DriveType.Removable` paragraph |
| Absent, malformed, unreachable catalog | "Catalog bootstrap": table and last paragraph |
| `.bak` | "A safety copy comes first" |
| Refusal when the file changed or had damaged entries | "A changed file is never overwritten", "Damaged entries block a save" |
| Three settings entries, never a catalog; log content | "Settings and the log" |
| Skip only by full content proof against the newest complete v2 archive | "Unchanged means no new archive" |
| Manifest | Section 3 "Manifest" |
| Partial archives | Section 3 "Partial archives" |
| Exact time comparison | Section 2 "What is compared" |
| "Not fully checked" counts as needing a backup | Section 2, sentence under the table |
| Order of archives by file time and name stamp | Section 2 refers to *Restore*, where the rule stands; not repeated |
| v1 backups with a stale list | Stay in section 4; section 2 and the manifest paragraph refer to them |
| MB/s; status check in the background | Section 3 "Progress"; section 2 "The check of all games runs in the background" |
| Download holds no `games.json` (D-09) | "Catalog bootstrap" |

## Removed v1 sentences

| Removed | Reason |
|---|---|
| "Backup and restore are both in v1", heading "Scope (v1)", "rejected for v1" | Reworded without the version; `SPEC.md` at tag `v1.0.2` is named as the v1 text |
| Drive-relative and rootless `backupRoot` "is v1's behaviour and stays so" | `E:backups` is not true in v2: refused (BHV-PATHS-031). `/backups` is described as before |
| "Windows environment variables" for `saveDirTemplate` | v2 expands the five named variables only |
| "Why there is no settings.json" reasoning | Replaced: the file exists; the reason `backupRoot` is not in it is kept |
| "The loaded path is always visible in the UI" | Replaced by the status bar (file name, full path as tooltip) |
| Folder dialog for backup folder and Add game, "Scan", "Open the games list" | Replaced by the v2 names and flows |
| Refresh reports problems as at startup and keeps the previous list | Not true in v2, see case 2 |
| Status table with "Up to date", "2 days of play not backed up yet", "Backup folder unavailable", the shared "No save data yet" for a broken template | Replaced by the v2 states (`Strings.resx`, `GameState.cs`) |
| "only two meaningful directions"; comparison "answers how much recent play a restore would undo" | v2 status shows no span of play; the restore question does |
| Missing or empty save folder is an error | v2 reports "nothing to back up" and writes nothing |
| "The folder dialog opens on a detected external volume ... one click" | Replaced: "Browse…" starts there |
| "Entries checked against the source" | Replaced by verification by SHA-256 against the manifest |
| Both bullets on a backup folder inside the save folder, and on restore refusal there | Replaced by the overlap refusal |
| Warning for an archive larger than restore accepts | Not true in v2, see case 5 |
| "Backed up all N games" closing message with each warning | Replaced by the counted result line |
| Reminder "Yes runs Back up all changed" | Replaced by "Back up n games" and "Not now" |

## Cases for the owner: the old text and the code disagreed

Each sentence in SPEC.md now describes the code. None of these changed product code.

1. **`E:backups`.** The text said a drive without a root resolves against that drive's current folder and
   stays so (decision of 2026-12-10). The code refuses it (BHV-PATHS-031, a later change).
2. **Refresh on a broken file.** The text said the previous list stays and problems are reported as at
   start. `ShellViewModel.ShowRowsAsync` shows an empty list with the reason, and Refresh shows no report of
   damaged entries at all; the entries are just missing until a save is refused. No decision in
   `docs/DECISIONS.md` covers this.
3. **Left-out `.savegamebunker` folder.** The v2.0 block said the success message names it. Core attaches
   the note (`BackupNoteKind.LeftOutFolder`), the app never shows it. SPEC.md no longer claims the note.
4. **Partial warning.** The text said the warning names the unreadable file. The snackbar gives only the
   count (`Result_Partial_One`, `Result_Partial_Many`); the manifest names the files.
5. **Archive too large to restore.** The v1 text said a bulk backup warns. v2 Backup checks no restore limit,
   so such an archive is written without any warning and is refused at restore time.
6. **Overlap refusal text.** The v2.0 block said the folder dialog names both paths. It names the chosen
   folder and the game (`FolderChoice_OverlapInside`, `FolderChoice_OverlapContains`).
7. **"Without comment".** The first-backup folder question shows a general second-drive recommendation
   (`FolderChoice_Note`). SPEC.md says so; it does not react to the chosen folder.
8. **Volume type.** The text said it only picks a starting folder. The folder dialog also names the kind of
   drive beside its free space.
9. **Assumption marker.** Besides A1 and A8 the marker on the "Back up anyway" reading was removed; D-05
   confirms the planner defaults.

## Deviations from Plan

**1. [Rule 1 - Accuracy] Sentences follow the code where it differs from the old v2.0 blocks** (cases 3, 4,
6 and 8). The plan's method asks for this; listed because the blocks were expected to be folded in unchanged.

**2. Two extra commits** only rewrap lines of task 2 that ran past the line length.

**Out of scope, seen:** the section "UI (v2.0, Phases 7 and 8)" says the v2 build carries no offline copy of
the guide, while 09-05 records 21 help files each for `en` and `de` in the dry-run zip. It stands in 09-07's
half.

## Issues Encountered

None.

## User Setup Required

None.

## Next Phase Readiness

09-07 can fold the second half. The save-folder limit for online-only OneDrive files (D-03) is not in this
half; 09-07 owns it. REL-01 stays open until 09-07.

## Self-Check: PASSED

SPEC.md, docs/wiki/invariants/no-registry.md and docs/wiki/log.md exist; commits 5bc0bb5, ebd8a94, ed4021d and 4a91304 are ancestors of HEAD; the coverage classifier reports no error.
