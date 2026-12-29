---
type: behavior
description: "The overlap rule on resolved paths: a backup root, an archive folder and a save folder may not be equal, inside or containing, under any spelling, with a time limit and an Unknown verdict that fails closed"
last_verified: 2026-12-29
status: stable
applies_to: v2
sources:
  - SPEC.md#backup-destination
  - docs/DECISIONS.md#backup-and-restore
  - docs/wiki/pitfalls/final-paths-on-windows.md
---

# Layout overlap

Entries for the v2 rule that a backup root, a game's archive folder `<backupRoot>/<id>` and a save folder may not
be equal to, inside or contain one another (OD1, CAT-03). The rule compares resolved paths, so a junction, a
`subst` drive, an 8.3 name, a link or a loopback share gives the verdict of the plain path, and every resolve runs
behind a time limit so a dead share cannot freeze the app (CAT-04). A verdict is Disjoint, Overlap or Unknown:
Unknown never blocks a load or a save, and it blocks an action that would move save data. The same-volume layout
stays allowed. The v1 side of this rule is [Backup overlap](backup-overlap.md), which asserts the refusal through
the backup driver; this page holds the path rule itself and where it is applied. The tests hold the behaviour; this
page maps each ID to its test and does not restate the assertions. The Windows spellings are proven in App tests,
because the acceptance suite does not reference the App project and the portable canonicalizer cannot see them.

### BHV-LAYOUT-001 — Equal folders overlap
- **Test:** `LayoutCheckerTests.Equal_folders_overlap_as_a_save_folder_containing_the_backup_root` (Core tests)
- **Why it matters:** The rule: a backup root, a game's archive folder and a save folder may not be equal to, inside or contain one another (OD1). Equal folders read as a save folder containing the backup root.

### BHV-LAYOUT-002 — A save folder containing the backup root overlaps
- **Test:** `LayoutCheckerTests.A_save_folder_containing_the_backup_root_overlaps` (Core tests)
- **Why it matters:** [Overlapping backup and save folders](../pitfalls/overlapping-backup-and-save-folders.md): backups written into the folder they pack would pack themselves.

### BHV-LAYOUT-003 — A save folder inside the backup root overlaps
- **Test:** `LayoutCheckerTests.A_save_folder_inside_the_backup_root_overlaps` (Core tests)
- **Why it matters:** [Overlapping backup and save folders](../pitfalls/overlapping-backup-and-save-folders.md): a restore would replace a folder that holds archives, so the layout is refused before any file is touched.

### BHV-LAYOUT-004 — A save folder inside another game's archive folder that is a link overlaps
- **Test:** `LayoutCheckerTests.A_save_folder_inside_another_games_archive_folder_that_is_a_link_overlaps` (Core tests)
- **Why it matters:** [Final paths on Windows](../pitfalls/final-paths-on-windows.md): the archive folder is a link to elsewhere, so only the resolved path shows the save folder is inside it. Runs with a symlink or, on Windows, a junction; skipped with `platform: symlink` or `platform: junction` otherwise.

### BHV-LAYOUT-005 — A shared name prefix is not an overlap
- **Test:** `LayoutCheckerTests.A_name_that_only_shares_a_prefix_with_the_backup_folder_is_disjoint` (Core tests)
- **Why it matters:** `Backup` is not inside `Backups`. The comparison works on whole path segments, never on string prefixes, so the rule does not refuse a harmless layout.

### BHV-LAYOUT-006 — A spelling of a folder gives the verdict of the plain path
- **Test:** `LayoutCheckerTests.A_spelling_of_a_folder_gives_the_verdict_of_the_plain_path` (Core tests)
- **Why it matters:** [Final paths on Windows](../pitfalls/final-paths-on-windows.md): a folder below a missing folder, a trailing separator and `..` segments are other names for the same layout and must not change the verdict.

### BHV-LAYOUT-007 — A save folder reached through a link into the backup root overlaps
- **Test:** `LayoutCheckerTests.A_save_folder_reached_through_a_link_into_the_backup_root_overlaps` (Core tests)
- **Why it matters:** [Final paths on Windows](../pitfalls/final-paths-on-windows.md): the link is followed before the comparison, so a shortcut cannot hide an overlap.

### BHV-LAYOUT-008 — With no backup root every game is disjoint and the catalog loads
- **Test:** `LayoutCheckerTests.With_no_backup_root_every_game_is_disjoint_and_the_catalog_loads` (Core tests)
- **Why it matters:** With nothing to overlap, a catalog that names no `backupRoot` is never a layout problem (CAT-04: a load never fails on a verdict).

### BHV-LAYOUT-009 — A resolve beyond the time limit is unknown
- **Test:** `LayoutCheckerTests.A_resolve_beyond_the_time_limit_is_unknown_and_the_check_completes_without_it` (Core tests)
- **Why it matters:** [Final paths on Windows](../pitfalls/final-paths-on-windows.md): a dead share blocked one resolve for 21 s in the spike, so every resolve runs behind a 3 s limit (CAT-04). The check completes while the resolve is still blocked, and the verdict is Unknown, never a guess.

### BHV-LAYOUT-010 — A volume with an outstanding resolve is unknown without a second call
- **Test:** `LayoutCheckerTests.A_volume_with_an_outstanding_resolve_is_unknown_without_a_second_call_until_the_first_returns` (Core tests)
- **Why it matters:** [Final paths on Windows](../pitfalls/final-paths-on-windows.md): once one resolve on a volume misses the limit, the volume is marked slow, so a dead share costs one time limit per check and not one per path. The mark clears when the blocked call returns.

### BHV-LAYOUT-011 — A canonicalizer that returns null gives unknown
- **Test:** `LayoutCheckerTests.A_canonicalizer_that_returns_null_gives_unknown` (Core tests)
- **Why it matters:** A path that cannot be resolved fails closed: the verdict is Unknown, not Disjoint.

### BHV-LAYOUT-012 — RequireDisjoint maps each verdict to its outcome
- **Test:** `LayoutCheckerTests.RequireDisjoint_maps_each_verdict_to_its_outcome` (Core tests)
- **Why it matters:** The pre-action check Phases 4 and 5 run (CAT-03): an Overlap fails with its own error code, an Unknown fails with `LayoutUnknown` because an action never runs on a layout it could not check, and a Disjoint returns the canonical save folder.

### BHV-LAYOUT-013 — A save refuses an added overlap and a root change into a save folder
- **Test:** `LayoutCheckerTests.A_save_refuses_an_added_overlap_and_a_root_change_into_a_save_folder_but_allows_the_rest` (Core tests)
- **Why it matters:** [Design decisions](../../DECISIONS.md#backup-and-restore), OD1: the catalog writer refuses a layout it would create, writes nothing and makes no `.bak`. An Unknown at save time is allowed, because a save moves no save data, and an overlap that already existed and was not touched does not block an unrelated edit (see BHV-LAYOUT-019 for the unchanged game a new archive folder overlaps).

### BHV-LAYOUT-014 — A load reports an overlapping game and still returns every game
- **Test:** `LayoutCheckerTests.A_load_reports_an_overlapping_game_and_still_returns_every_game` (Core tests)
- **Why it matters:** CAT-04: the load reports the verdicts in `CatalogLoad.Layout` and never drops a game or fails on them, so the user can see and fix the layout.

### BHV-LAYOUT-015 — A junction spelling gives the plain verdict
- **Test:** `LayoutWindowsFixtureTests.A_junction_spelling_gives_the_verdict_of_the_plain_path` (App tests)
- **Why it matters:** [Final paths on Windows](../pitfalls/final-paths-on-windows.md): proven on the real `WindowsPathCanonicalizer`, because the acceptance suite does not reference the App project. Skipped with `platform: junction` when the junction cannot be made.

### BHV-LAYOUT-016 — A subst spelling gives the plain verdict
- **Test:** `LayoutWindowsFixtureTests.A_subst_spelling_gives_the_verdict_of_the_plain_path` (App tests)
- **Why it matters:** [Final paths on Windows](../pitfalls/final-paths-on-windows.md): a `subst` drive is another name for a folder, so its verdict must match the plain path. Skipped with `platform: windows-paths` when no drive letter is free.

### BHV-LAYOUT-017 — An 8.3 spelling gives the plain verdict
- **Test:** `LayoutWindowsFixtureTests.An_8_3_spelling_gives_the_verdict_of_the_plain_path` (App tests)
- **Why it matters:** [Final paths on Windows](../pitfalls/final-paths-on-windows.md): a short name is another spelling of the long folder. Skipped with `platform: windows-paths` on a volume with 8.3 names disabled.

### BHV-LAYOUT-018 — A loopback admin-share spelling gives the plain verdict
- **Test:** `LayoutWindowsFixtureTests.A_loopback_admin_share_spelling_gives_the_verdict_of_the_plain_path` (App tests)
- **Why it matters:** [Final paths on Windows](../pitfalls/final-paths-on-windows.md): `\\localhost\C$` names the local drive. The spike could not observe it on the dev host, so the fail-closed mapping is proven here, and the test skips with `platform: windows-paths smb-loopback` where admin shares are off. It runs on a CI Windows runner.

### BHV-LAYOUT-019 — A save that adds a game whose archive folder overlaps an unchanged game is refused
- **Test:** `LayoutCheckerTests.A_save_that_adds_a_game_whose_archive_folder_is_a_link_into_an_unchanged_games_save_folder_is_refused` (Core tests)
- **Why it matters:** CAT-03: adding game `foo` adds a backup-side folder `<root>/foo`, and that folder can be a link into another game's save folder. Checking only the added game would pass it, and the overlap would show up at the next load or at the first action. When a save adds or changes anything, the whole set is checked and a newly appearing overlap on any game refuses the save with the file untouched. An overlap the user already had at the last load stays reported, not blocking. Runs with a symlink or, on Windows, a junction; skipped with `platform: symlink` or `platform: junction` otherwise.

### BHV-LAYOUT-020 — A verbatim path with a dot segment does not resolve
- **Test:** `LayoutWindowsFixtureTests.A_verbatim_path_with_a_dot_segment_does_not_resolve` (App tests)
- **Why it matters:** [Final paths on Windows](../pitfalls/final-paths-on-windows.md): `Path.GetFullPath` leaves a `\\?\` path alone, so a `.` or `..` segment would reach `CreateFileW` literally, the open would fail as "missing" and the walk would judge the lexical path instead of the folder it names. The canonicalizer answers Unknown for it, like any path it cannot resolve. The same path without the dot segment still resolves.

### BHV-LAYOUT-021 — A busy thread pool does not make a folder unknown
- **Test:** `BusyThreadPoolTests.A_busy_thread_pool_does_not_make_a_folder_unknown` (Core tests)
- **Why it matters:** CAT-04: the 3 s limit is for a disk or share that does not answer. A resolve that waited in the pool behind other work spent the limit before it had asked anything, so a healthy folder was Unknown, its whole volume was marked slow and a backup or restore was refused. Each resolve runs on a thread of its own.
