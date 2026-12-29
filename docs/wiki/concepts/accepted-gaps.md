---
type: concept
description: "Gaps and accepted security risks of version 2.0.0 that SPEC.md does not name as limits"
last_verified: 2026-12-29
status: stable
applies_to: v2
sources:
  - SPEC.md
  - docs/DECISIONS.md
---

# Accepted gaps of 2.0.0

The limits a player should know are in [SPEC.md](../../../SPEC.md). This page holds what is smaller than that:
gaps the owner accepted for a later version on 2026-12-29, and risks accepted in the security reviews. None of them
is a promise to change anything.

## Gaps for a later version

- A drive without a slash (`E:backups`) is refused as the backup folder. Taking it needs a decision on which folder
  it means.
- Refresh on a broken games list shows an empty list with the reason instead of keeping the previous one.
- The backup result carries a note about a left-out `.savegamebunker` folder, and the window never shows it.
- The warning for an incomplete backup gives the number of files that could not be read, not their names.
- The refusal of overlapping folders names the folder and the game, not both paths.
- The language switch of the user guide breaks when a folder above `help/` is named `en` or `de`, because
  `alternate.html` replaces the first such segment of the path. Seen by reading the script, not tried.
- The warning that a backup is too large to restore is a short message; neither the row nor the detail pane keeps
  it, and the safety copy of a restore gets none.
- The list of files inside an archive is capped at 64 MiB (`Manifest.MaxBytes`), and verification refuses a larger
  one. A save folder with several hundred thousand files would get no backup ("verification failed") instead of a
  warning. Found by reading the code, not tried.
- Comments in `scripts/check-test-skips.ps1` still speak of version 1. Its behaviour is unaffected.
- The search box has no singular form and can read "Search 1 games".

## Accepted security risks

- Another local account can create `Global\SavegameBunker.<SID>` first and keep the app from starting. It gains
  nothing beyond that; counting access denied as running is deliberate (OD25).
- A token scan in the architecture tests can be evaded with a `using` alias such as `using F = System.IO.File;`.
  The assembly-reference tests are the second layer; the remaining risk is accepted for the two exempt App folders.
- Deleting one archive takes a path the listing produced and removes that one `.zip` through the file seam, never a
  folder.
- The engine holds no lock between two restores of one target; the single-slot operation queue is the lock
  ([Design decisions](../../DECISIONS.md#backup-and-restore)).

## Ideas that need their own design

- Undoing a completed restore swap needs its own journaled operation. The safety copy is the way back today.
- Real OneDrive Cloud Files placeholders were never generated in tests.
