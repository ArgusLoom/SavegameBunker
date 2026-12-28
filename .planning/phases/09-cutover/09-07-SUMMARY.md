---
phase: 09-cutover
plan: 07
subsystem: docs
tags: [spec, documentation, v2, cutover, known-limits, reproducible-build]

requires:
  - phase: 09-cutover
    provides: the first half of SPEC.md as one version 2 text (09-06), the stale-list rules (09-02, 09-03) and the release pipeline (09-05)
provides:
  - SPEC.md as one text that describes version 2, with the sections "UI", "Performance" and "Release build"
  - the known limits of version 2, grouped
  - a draft wording of the reference machine for the owner
affects: [09-09 and 09-10 (user guide), 09-12 (checkpoint file takes the hardware draft), 09-13 (owner confirms the wording and reads the cases below)]

actuals:
  tokens: 72000
  tasks: 2
  commits: 3
commits: 3
plan_head_before: 48251db1385bc124fe52186e4d22f48a6c391f8c
plan_head_after: fb91c344d023f878c572f76301b3241da42320bd

tech-stack:
  added: []
  patterns: []

key-files:
  created: []
  modified:
    - SPEC.md
    - docs/wiki/behaviors/ui-dialogs.md
    - docs/wiki/behaviors/ui-main-window.md
    - docs/wiki/log.md

key-decisions:
  - "Where an old sentence and the code disagreed and no decision covered it, SPEC.md now describes the code; the cases are listed for the owner"
  - "Add, Find games, drop and Change save folder are described once, in the catalog feature; the UI section does not repeat them"
  - "The reference machine carries the mark (draft wording) in SPEC.md until 09-13"

requirements-completed: []

coverage:
  - id: D1
    description: "SPEC.md restore, UI and error handling describe version 2 in one text"
    requirement: "REL-01"
    verification:
      - kind: other
        ref: "Task 1 verify command of 09-07-PLAN.md (quoted lines, heading UI, headings naming v1 or v2.0, planning ids, old anchor, scripts/lint-wiki.ps1)"
        status: pass
    human_judgment: true
    rationale: "The command checks form only. Whether no guarantee was dropped or added needs a reader; the tables below are the aid."
  - id: D2
    description: "SPEC.md names the known limits, the start times and the reproducibility claim"
    requirement: "REL-02"
    verification:
      - kind: other
        ref: "Task 2 verify command of 09-07-PLAN.md (quoted lines, claim, limits, figures, stale paragraphs, scripts/lint-wiki.ps1)"
        status: pass
    human_judgment: true
    rationale: "The hardware wording and the reading of the limits are the owner's (09-13)."

duration: about 12min
completed: 2026-12-28
status: complete
---

# Phase 9 Plan 07: Second half of SPEC.md describes version 2 Summary

**SPEC.md is now one version 2 text to its end: restore in the order of `RestoreEngine`, one "UI" section,
the known limits of version 2 in five groups, the measured start times and a reproducibility claim limited
to the exe on the same CI image with the same SDK version.**

## Task commits

| Task | Commit | Subject |
|---|---|---|
| 1 | `ef70672` | docs(09-07): describe version 2 restore, window and error handling |
| 2 | `17a8461` | docs(09-07): rewrite the known limits and add performance and release build |
| 2 | `fb91c34` | docs(09-07): name the list groups in the order the window shows them |

## Verification

| Check | Result |
|---|---|
| Task 1 verify command | first run exit 1: my log entry landed inside the format line of `docs/wiki/log.md` (lint 1 error); entry moved, then exit 0, `Wiki lint: 0 error(s), 0 warning(s).`; run again after task 2 (without lint): exit 0 |
| Task 2 verify command | exit 0, `Wiki lint: 0 error(s), 0 warning(s).`; grep parts run again after the last commit: exit 0 |
| Order in "4. Restore" against `RestoreEngine.cs` and CLAUDE.md | read step by step; same order, with the journal, the second folder check and the late-write check the code has |
| Quoted app texts against `Strings.resx` | all found; the only two misses of the check are the plain words "working" and "hung" |
| Computer name and user name of this machine in SPEC.md | 0 matches |
| `v2.0` in SPEC.md | none |
| Unpack folder under `%TEMP%\.net` | present on this machine after the smoke start of 09-04, holding the WPF native DLLs, so SPEC.md states it |
| `dotnet build`, `dotnet test`, app start | not run: the dispatch forbids them for this plan |

## Where the old blocks of these sections went

| Old block | Rules now in |
|---|---|
| "4. Restore": source folder, list, newest-first order | "The backups of a game" |
| Safety backup before anything, `-pre-restore`, partial safety backup removed | "Ask first" and steps 1 and 2; the question now comes first |
| Prompt naming folder, safety backup and direction of change; decline removes the safety copy | "Ask first"; a decline writes nothing, so nothing is removed |
| Extract to sibling, rename aside, rename in, rename back on failure | steps 4, 7 and 8 |
| Unreachable root, no backups, corrupt archive | "Refused before the question"; no backup leaves Restore off (UI) |
| Delete button, no pruning; "exact contents" is safe because of the safety backup | "Deleting a backup"; the sentence after step 10 |
| Block: order, ask first, refused before the question | "After yes", "Ask first", "Refused before the question" |
| Block: stale list | "A v1 backup with a stale list" |
| Block: probe, safety copy, journal, extraction, linked folder, late writes, proof, trash, cancel, cleanup, leftovers | steps 1 to 10, "A linked save folder", "Cancel", "The result" |
| Block: interrupted restore and recovery prompt | "Interrupted restore" |
| Block: restore in the window; status after a restore | "Ask first", "Cancel", "The result"; "Status after a restore" |
| "UI (v1, minimal)": one list, per-row buttons, background status, window actions, checkboxes, refuse to close, no onboarding | replaced by "UI": zones, detail pane, menus, first run, "Closing" |
| "UI (v2.0)": three zones, keys, Settings menu, usable first, start order, dialog, closing, place, theme, About, small windows, deferred | "UI" |
| "UI (v2.0)": Add a game, PCGamingWiki, drop, Find games, Remove from list | feature "1. Catalog" (ranking, Add game off, Select all/none, drop overlay text, link in Change save folder moved there) |
| "UI (v2.0)": delete one backup, shortcuts | "Deleting a backup"; "UI" |
| "UI (v2.0)": status words | the table of section 2 and the group names in "UI" |
| "UI (v2.0)": catalog never overwritten | already in "Data Model", "The app rewrites the catalog only when..." |
| "Error Handling" list and its block | one list |

## Removed v1 sentences

| Removed | Reason |
|---|---|
| Safety backup carries `-pre-restore`; safety copy before the question; removed on decline | replaced by ask first and an ordinary backup |
| "your saves have changed in the last 2 days" | replaced by the text of `Restore_Prompt_Newer` |
| Cancelling the list selection restores nothing | there is no restore window in version 2 |
| Restore disabled only while `backupRoot` is unset or unreachable | not true: also for a game without a backup, blocked, or with an unfinished restore |
| Errors shown as MessageBox | not true in v2: dialogs inside the window |
| .NET `ExtractToDirectory` refuses zip slip | replaced: own extractor, refused entry names |
| A bulk engine "has no bulk restore" | internal; the window restores several games one after another |
| Dates of decisions ("Removed 2026-07-24", owner notes) | mean nothing to a public reader |

## Known limits: the context table

| Row | Sentence in SPEC.md |
|---|---|
| Other machine, same disk, known-games snapshot, links, untrusted files, caps (kept) | "Another machine or account.", "Same disk.", "The known-games table", "Links.", "Untrusted files.", "Size." |
| Consistent snapshot | "Correct hashes do not make a consistent snapshot: each file can be verified and the set still not fit together." |
| Wall clock | "A backup without a manifest is compared by local wall-clock times" |
| Checking later | "A backup of 1.0.x has no manifest: only length and CRC-32 can be checked, and only at a restore." |
| FAT32 guard window and write race | removed |
| High Contrast | "High Contrast, screen-reader support and Alt access keys are deferred." |
| Not carried | "It does not carry an alternate data stream, hard links (each name is packed as its own file), file attributes or access lists (ACLs)." |
| Explorer paths | "a manual restore in Explorer can fail on paths over 260 characters" |
| `.savegamebunker/` | "While it is there, a v2 restore cannot prove that the old save folder is fully backed up" |
| Case of 09-02 and 09-03 | "A v1 backup with a stale list (see *Restore*). The app cannot prove who made an archive" |
| DOS times | "ZIP entry times are local DOS times with two-second steps" |
| Folder entries, exFAT and FAT32 | "folder entries are not forced to disk" and "exFAT and FAT32 have no journal" |
| Synced folder | "A restore into a folder that a sync client watches makes the client upload the change again." |
| Case sensitivity | "Folders with per-directory case sensitivity switched on are not supported" |
| Comments lost by 1.0.x | "When 1.0.x saves the games list, comments and entries it does not know are lost." |
| OneDrive (D-03) | "Save folders with online-only OneDrive files were not checked with a real client." |
| Portable run | "`settings.json`, `proven-equal.txt` (finished checks), restore records and logs", and "native files under `%TEMP%\.net`" |
| Containment rule | "Three folders apart." |

## For the owner

**Hardware wording (D-10), draft, for 09-12 to copy into the checkpoint file:**

> a mobile x86-64 processor with 4 cores and 8 threads, 32 GB of memory and an NVMe solid-state drive,
> Windows 11

Read from the machine used for this plan (system drive). That the 07-14 start times were measured on it is
assumed.

**Cases where the old text and the code disagreed, or the code says more.** SPEC.md describes the code in
each; no product code changed.

1. **Group order.** The old text had "No save data yet" before "Backed up"; `GameGroup` has it last. Fixed
   in section 2 (written by 09-06) and in "UI".
2. **Failures.** "A failure is a blocking dialog" was not all: a folder or file that cannot be opened is red
   text in the status bar.
3. **"A cancelled action says nothing."** A cancelled scan, folder copy or first folder question shows a
   short message. SPEC.md now says it only of a cancelled or declined backup or restore.
4. **"The result names the archive that served."** The message does not name it; "Show in folder" and the
   mark in the backup list do.
5. **Files changed while read.** Only the manifest lists them; the app reports nothing. Named as a limit.
6. **Status edge (BHV-STATUS-152).** "It never reads backed up because of the old list" is too strong for a
   file of the same length with an older time. The sentence is not repeated; the edge is a limit.
7. **A fourth archive limit:** more than 16 entries in `.savegamebunker/` is refused.
8. **Unreadable journal.** Its prompt still offers "Keep the folders and stop asking", which deletes the
   journal; "preserved" holds until the user chooses that.

## Deviations from Plan

**1. [Rule 1 - Accuracy] Sentences follow the code** (cases above), including one group order line in the
first half, which is outside this plan's sections.

**2. Catalog feature extended.** Details of the old UI block that belong to Add, Find, drop and Change save
folder moved into "1. Catalog" so that they stand once. Also corrected there: "the whole Windows folder" to
"a whole Windows folder such as Documents".

**Out of scope, seen:** `docs/wiki/behaviors/ui-shell.md` BHV-UI-298 still says that the v2 build ships no
`help` folder yet. It holds for a local build; the release download carries the folder since 09-05. The page
is not in this plan's files.

## Issues Encountered

None beyond the log entry named under Verification.

## User Setup Required

None.

## Next Phase Readiness

SPEC.md is complete for version 2. REL-01 and REL-02 stay open: later plans of this phase list them too. 09-09 and 09-10 rewrite the user guide; 09-13 takes the hardware wording
without its draft mark.

## Self-Check: PASSED

SPEC.md, the three wiki files and this summary exist; commits ef70672, 17a8461 and fb91c34 are ancestors of HEAD; the coverage classifier reports no error.
