# Returns of plan 01-06

## Index lines

- invariants: - [Restore ordering](invariants/restore-ordering.md): restore protects the current save set first, extracts to a temp sibling, moves the old folder aside and renames the new one in, in that order.
- invariants: - [The save folder is never left half-written](invariants/save-folder-never-half-written.md): after a restore the save folder holds the whole previous set or the whole archive, and a failed restore leaves it as it was.
- invariants: - [A partial archive is named](invariants/partial-archive-is-named.md): a backup that could not read every file is named `-partial`, never counts as complete, and a backup with nothing readable writes nothing.
- invariants: - [Links are never followed](invariants/links-are-never-followed.md): backup, the empty-check and the status scan never walk into a junction or symlink, while OneDrive cloud files are ordinary data.
- invariants: - [Absent is not the same as malformed](invariants/absent-versus-malformed-catalog.md): an absent `games.json` is seeded, a malformed one is reported and never overwritten.
- invariants: - [The destination is the user's choice](invariants/destination-is-the-users-choice.md): v1 honours any backup folder including one on the save data's own volume; v2 refuses overlapping folders only (OD1).
- invariants: - [No silent failure](invariants/no-silent-failure.md): every failed action gives visible feedback; services return results instead of throwing.
- invariants: - [Untrusted archive limits](invariants/untrusted-archive-limits.md): restore refuses an archive over 100,000 files or 32 GB uncompressed before extracting.
- invariants: - [No registry, no install detection](invariants/no-registry.md): the app never reads the registry, detects installs, launches or uninstalls games.
- top level: - [About this wiki](about.md): origin, layout, frontmatter, page-type rules, operations, lint and the adaptations from Keystone.

## Log lines

## [2026-12-08] create | invariants from SPEC and DECISIONS

Created nine invariant pages from `SPEC.md`, `docs/DECISIONS.md` and the code at `v1.0.2`: `restore-ordering`, `save-folder-never-half-written`, `partial-archive-is-named`, `links-are-never-followed`, `absent-versus-malformed-catalog`, `destination-is-the-users-choice`, `no-silent-failure`, `untrusted-archive-limits` and `no-registry`. Each states the promise, why it exists, the failure modes it guards against, the v1 behaviour with `@v1.0.2` line citations and, where a decision changes it, the v2 change (OD1, OD8, OD12, OD13, OD15, OD17, OD20). `verified_by` is empty until the port plans' invariant links are merged.

## Unmapped rows

## Invariant links
