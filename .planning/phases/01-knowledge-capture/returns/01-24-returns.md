# Returns of plan 01-24

## Index lines

- concepts: - [Archive layout](concepts/archive-layout.md): what is inside a backup archive, files at the root with forward-slash names and no directory entries, how it is verified, and the manifest folder of OD12.
- concepts: - [Archive naming](concepts/archive-naming.md): how v1 names an archive, the timestamp, the `-pre-restore`, `-partial` and `-N` suffixes, the collision ladder and how a name is read back.
- concepts: - [Known folders](concepts/known-folders.md): why templates use the `%DOCUMENTS%` and `%SAVEDGAMES%` pseudo-variables, how they are resolved and converted back, and why `%USERPROFILE%` is wrong on a relocated machine.
- concepts: - [Reparse points](concepts/reparse-points.md): how junctions, symlinks and OneDrive cloud placeholders differ and how v1 treats each, with the two limits OD17 leaves to v2.
- concepts: - [Threading and progress](concepts/threading-and-progress.md): how v1 keeps filesystem work off the UI thread, with Task.Run around synchronous services, progress reporters built on the UI thread and dialogs marshalled by one service.
- concepts: - [Wall-clock comparison](concepts/wall-clock-comparison.md): how the save-versus-backup verdict compares two local wall-clock times, the restored-archive hint and the cases where the clock misleads.

## Log lines

## [2026-12-08] create | concept pages

Created six concept pages that the behaviour pages and the other returns point at: `concepts/archive-naming.md` (name format, the `-pre-restore`, `-partial` and `-N` suffixes, the 100-name collision ladder, how a name is read back, notes for OD8, OD12 and OD15), `concepts/archive-layout.md` (files at the archive root, no directory entries, entry times, what the walk leaves out, verification, the OD12 manifest folder), `concepts/reparse-points.md` (junction, symlink and OneDrive placeholder, the `LinkTarget` test, and the two limits of the rule that OD17 leaves to v2), `concepts/known-folders.md` (the two pseudo-variables, their resolution and the longest-match conversion back), `concepts/threading-and-progress.md` (v1's threading arrangement and the test host without a synchronization context) and `concepts/wall-clock-comparison.md` (the eight-step verdict rule and the restored-archive hint). All cite v1 code at `v1.0.2`. Pages touched: the six new concept pages.

## Unmapped rows

## Invariant links
