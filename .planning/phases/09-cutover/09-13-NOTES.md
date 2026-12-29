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
