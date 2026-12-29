# 09-13 notes: size warning and the owner's text answers

2026-12-29. First half of step 1 of the "Amendment of 2026-12-29". The plan is **not** finished: no SUMMARY, not
marked complete, nothing pushed. Still to do in step 1: no tracked file outside `.planning/` depends on
`.planning/`. Then steps 2 and 3.

## Commits

| Commit | Content |
|---|---|
| `f7cc9ec` | the warning: Core, App, tests, wiki, `SPEC.md`, `docs/DECISIONS.md`, both guides, UI-SPEC section 16 |
| `520afec` | hardware wording without the draft mark, release date 2027-01-01, stale-list line marked confirmed |
| `dedea65` | accepted gaps in `.planning/WISHLIST.md` |

## Texts in the app (drafts: the owner asked for the warning, not for these words)

- One game, second line under the usual result, with "Show in folder":
  "This backup is too large for the app to restore (limit: 100,000 files, 100,000 empty folders, 32 GB). You can
  unzip it by hand."
- Several games, a line under the counts in the band:
  "Too large for the app to restore (limit: 100,000 files, 100,000 empty folders, 32 GB). You can unzip these
  backups by hand: {names}"

The numbers come from the constants of `RestoreArchiveInspector` and are formatted by the app. It writes 1024^3 as
"GB" everywhere; the documents say "GiB".

## Choices made

- On "Already backed up" the follow-up "Show in folder" replaces "Back up anyway"; the latter stays in the menus.
- The unchanged game says it too: the reuse decision has read the list of files anyway.
- The band got its own wrapping line (`BandNote`). The caption is one line with an ellipsis and would have cut the
  text.
- No `CHANGELOG.md` line: none there says otherwise.
- The release date stands only in the `CHANGELOG.md` heading (the release build reads it there); no test pins it.

## Checks

- Red first: Core 7 of 66 failed, App 5 of 50 failed, each on the new assertions.
- Release build with `-warnaserror`: 0 warnings, 0 errors.
- Whole suite, three projects at once: Core 1558 passed, 22 skipped, 0 failed; acceptance 423 passed, 6 skipped;
  App 1429 passed, 8 skipped. Skip gate: 3446 results, 36 skipped, 0 failed; 356 of 359 `_V2` pass. Wiki lint: 0
  errors, 0 warnings.
- Both guides built with zensical; `scripts/verify_help_pack_hrefs.py` passed.
- The window at 1000 x 500 was rendered once in both themes and looked at.
- The real app was not started (the later upgrade run does that).

## Open points

- The safety copy a restore makes can be over a limit; the restore says nothing. `SPEC.md` and the guides name it.
- The warning is a snackbar of six seconds for one game; nothing on the row or the detail pane keeps it.
- Found by reading the code, not tried: the list of files inside an archive is capped at 64 MiB
  (`Manifest.MaxBytes`), and the verification refuses a larger one. A save folder with several hundred thousand
  files would therefore get no backup at all ("verification failed"), not a warning. Older than this change.

## Step 1, second half: knowledge moved into tracked documents (2026-12-29)

Commits: `774e25b` (UI spec), `21ee149` (knowledge), `65f696c` (references). Nothing in `.planning/` was moved or
deleted.

### What was moved

| Content | From | To |
|---------|------|----|
| The window as built, sections 1 to 16 | `phases/06-design/06-UI-SPEC.md`, checked against `Strings.resx`, XAML, App tests | `docs/UI-SPEC.md` |
| 10 design pictures | `phases/06-design/ui-spec/` | `docs/ui-spec/` |
| OD1 to OD25 | `MILESTONE-CONTEXT.md` section 6 | `docs/DECISIONS.md`, "Owner decisions" |
| What v2.0 rejected | `MILESTONE-CONTEXT.md` section 7 | `docs/DECISIONS.md`, "Considered and rejected" |
| Why `10.0-all` and `xunit.v3.mtp-off` | `research/STACK.md` | `docs/DECISIONS.md`, "Build and dependencies" |
| Recovery state table, step sequences, failure mapping | `phases/05-restore/05-01-PLAN.md`, checked against `RestoreRecoveryTable.cs`, `RestoreRecovery.cs`, `RestoreEngine.cs` and the table tests | `docs/wiki/concepts/recovery-state-table.md` |
| Requirement ids, one line each | `REQUIREMENTS.md` | `docs/wiki/concepts/requirement-ids.md` |
| Gaps for 2.0.0, accepted security risks | `WISHLIST.md`, `09-13-NOTES.md`, `*-SECURITY.md` | `docs/wiki/concepts/accepted-gaps.md` |
| Ban lists that ban nothing | `research/STACK.md`, `research/PITFALLS.md` | `docs/wiki/pitfalls/banned-api-list-gaps.md` |
| WPF-UI style keys | `phases/07-app-shell/07-RESEARCH.md` | `docs/wiki/pitfalls/ui-wpfui-style-keys.md` |
| Compression figures, ZIP entry time and name behaviour | `spikes/03-compression-level/`, `research/STACK.md` | `docs/wiki/sources/dotnet-zip-and-file-apis.md` |

The recovery table differs from the plan text where the code says more: coverage is `NotChecked` when the walk left
out a link or a `.savegamebunker` folder, and a failed delete of the staging folder ends the action with a leftover.

### Left only in `.planning/`

| What | Why |
|------|-----|
| Plans, summaries, verification, validation and UAT logs, review files and their fixes | Process. What they decided is in SPEC, DECISIONS, the wiki or a test |
| `codebase/` | A description of v1; what mattered is in the wiki, and the files are in the tag `v1.0.2` |
| `milestones/`, `RETROSPECTIVE.md`, `ROADMAP.md`, `STATE.md`, `PROJECT.md` | History and position; the v1 lessons are wiki pitfalls already |
| Phase `CONTEXT` decisions (`D-nn`) | Those that still shape the product are rows of DECISIONS; the bare ids stay in code and wiki |
| `PA-nn`, `G-nn`, `A-nn` planner assumptions | Same: the ones confirmed are rows of DECISIONS; the ids have no key outside `.planning/` |
| `research/` and `RESEARCH.md` files beyond the rows above | Held by wiki pitfalls, SPEC or the code, or about choices already closed |
| Spike raw outputs and harnesses (`spikes/`) | The results are in the wiki pitfall and source pages; a rerun needs the harness, which only `.planning/` holds |
| `WISHLIST.md` ideas (tiers 1 to 3) | A backlog, not knowledge |
| Design brief, variants, v1 screenshots and the other artboards | Superseded by the built window |
| Accepted risks of phases 1, 3 and 5 about packages and process | No property of the product |
| Flaky-test notes in `STATE.md` | Passing observations, not confirmed causes |

### Differences between the UI spec of phase 6 and the built window

The document states the built behaviour. Larger differences: group headers do not stick; "can't check" is its own
group, not part of "needs you"; the row menu holds every row action; the dialog for an unexpected error does not say
that nothing was changed; the suggestions under the game name are the app's own control, at most eight; the list,
the snackbar and the suggestions use other controls than planned; the facts have a "Last changed" row and backups
are shown in pages of 50.

### Proof

Scratch clone with `.planning/` removed and committed there: `git grep` for the folder name finds only the
`CLAUDE.md` "Planning workflow" section; wiki lint 0 errors and 0 warnings; script self-tests 67 passed; Release
build with `-warnaserror` 0 warnings; Core 1558 passed and 22 skipped; acceptance 423 passed and 6 skipped; skip
gate exit 0. App suite in the main tree: 270 and 1159 passed, 8 skipped.

### Open points

- The ten pictures carry a `caBX` content-credentials block that names Claude and Anthropic. No user data was seen
  in it. The repository is public; strip the block if it should not be there.
- The search box reads "Search 1 games" (`List_SearchPlaceholder` has no singular), against the title of BHV-UI-234.
- Many `Strings.resx` comments still say "draft" for texts the owner accepted on 2026-12-28.
- Some v1 concept pages of the wiki still describe v2 as future work.
- `.planning/` is not in `.gitignore` yet; the last package for `main` does that.

## Reviews and hardening (2026-12-29)

- First review: fixed in `38b4080`, `bca64a3`, `94714dc`, `8188d1b`; the red gate of `a370e57` in `a67c8e1`, `647ddc3` and `5453b59`.
- Second review and second audit (requested by the owner): no open blocker after `56e47d0`. Their two reports stay local and uncommitted until 2.0.0 is released.
- Left for later: hashes for the packages that build the guide, and the order "release before attestation".
- For the owner: whether 1.0.2 gets a security note when 2.0.0 is out, and the first name in older commits of this branch. The seven packages for `main` must not carry that name: the boundary trees need the two neutral lines of `ac771e3`.
- Owner's answers (2026-12-29, German): "ja, vornamen ersetzen und kurzen hinweis zu 1.0.2 machen". The seven packages carry the neutral name. A short security note for 1.0.2 is drafted locally and is published only together with 2.0.0.
- Trial of the seven packages in a throwaway clone: each builds with 0 warnings and 0 errors, none holds `.planning/`, and the last one differs from the tip only by the ignore line. The real candidate is built after the owner's part A.
