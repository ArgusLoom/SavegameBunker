# Phase 9 Plan Reviews

Two reviews of 09-01 to 09-15 at commit `7f4f23a`, both 2026-12-28: **O** (Claude Opus 5.6, own context, ran tests and a prototype
in clones) and **X** (external AI, read only, handed over by the owner). Both verdicts: READY AFTER FIXES. The findings below were
checked against the code and the plans before anything was changed.

## Adopted

| Finding | Severity | Change |
|---|---|---|
| O F-01: when the rename of the data folder fails, the smoke script goes on and its `finally` deletes the owner's settings, logs and restore journals | HIGH | 09-04: `$ErrorActionPreference = "Stop"`, exit 5 before anything is started or deleted. Same rule in 09-08, 09-12, 09-14, 09-15; 09-11 refers to 09-04. Tried on a fake folder with a locked file: nothing was deleted |
| Found while testing F-01: Windows reports the time of a subfolder late, so the comparison before and after fails although nothing changed | MEDIUM | Start rule and script compare folders by path only, files by path, time and hash |
| O F-02, X HIGH: shape B accepts other content of the same length | HIGH | 09-02: shape B keeps the SHA-256 check of the files and ignores only the empty folders; test and mutation check |
| O F-03, X HIGH: the status says "backed up" because of a stale list | HIGH | 09-03: the status uses a list only when it fits its ZIP (BHV-STATUS-152) |
| O F-04, X HIGH: the exe of the released commit is never tried before the tag | HIGH | 09-14: dry run on `main` and the upgrade with that exe; 09-15: tag and released exe must be the tried ones, otherwise the upgrade runs on the release |
| O F-05: a leftover `.savegamebunker` makes the next v2 restore keep the old save folder and warn | MEDIUM | 09-05, 09-07, 09-09 explain it; 09-12 observes it |
| X: `BuildDate` of the local test could end up in the workflow | MEDIUM | 09-05 names the CHANGELOG date as the source |
| X: the CI image alone does not give the same bytes | MEDIUM | 09-05, 09-07, 09-08: "same CI image with the same SDK version"; D-07 stays, no SDK pin |
| X: README and guide could lose the v2 menu entries that replaced v1 buttons | MEDIUM | 09-08, 09-09 name the entries and check them |
| X: "games.json unchanged" was only a sentence in a file | MEDIUM | 09-12 compares the two files; 09-15 looks for a games list without regard to case |
| O F-06: the question for a stale `-partial` backup does not say that files are missing | LOW | 09-02 |
| O F-07: v1 backups that stay refused were not all named | LOW | 09-02, 09-05, 09-12 |
| O F-08: later plans can cite new branch hashes | LOW | 09-13 counts again |
| O F-09: the repeat of an interrupted upload fails | LOW | 09-05: `--clobber`, `--draft=false` (not tried on GitHub) |
| O F-10: a dispatch right after a push cancels its CI run | LOW | 09-13, 09-14 wait first |
| O F-11: guide, picture and `LICENSE` were not compared with the accepted commit | LOW | 09-13 |
| O F-12: `proven-equal.txt` was not named | LOW | 09-05, 09-07, 09-08 |

## Adopted in another form

- X wants "not fully checked" for every game whose newest archive is stale. 09-03 passes the archive over instead: an older v2 backup
  that fits its list and equals the saves is a true "backed up". Without one the game reads "not fully checked".
- X wants the source commit to equal `origin/dev/refactoring`, and the tag to equal `origin/main`. Closing commits under `.planning/` come after
  both. 09-13 checks that nothing outside `.planning/` differs; 09-15 checks the tag against the commit tried in 09-14.
- X wants `CHANGELOG.md` in the comparison with the source commit. A corrected date may reach `main` before the tag, so the tag is tied to the
  tried commit instead.

## Rejected

- **X BLOCKER, 09-11: `>` does not capture the "V2 progress" line of `check-test-skips.ps1`.** Not so here. The verify commands run in bash and start
  `pwsh -File` as a process of its own, whose `Write-Host` output goes to standard output. Tried: the line arrives in the file. The objection holds only
  for a redirect inside PowerShell.

## Not changed, known

- An ordinary v1 `-partial` backup without a manifest has the gap of F-06 today as well. It is outside D-04.
- Three wrong acceptances under D-04 cannot be told from a real v1 backup: an edited v2 archive renamed to a later app name, the same with a save
  removed, and a v1 backup that lost files in a repair. The owner sees them in 09-UAT.md.

## For the owner at 09-13

- The status rule of 09-03 and the dry run on `main` in 09-14 were adopted on the recommendation of both reviews.
