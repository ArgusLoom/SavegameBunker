# Design decisions

The choices that shape SavegameBunker, and why. [`SPEC.md`](../SPEC.md) carries the full
behaviour; this page is the short version for anyone wondering "why doesn't it just…?".

## Scope

| Decision | Why |
|----------|-----|
| No uninstall, no launch, no registry access | Windows and Steam already do both, and they were the only reasons to read the registry. With them gone, nothing needs `InstallLocation` or `UninstallString`. |
| Every action works whether or not the game is installed | Save data outlives an uninstall; backing up the saves of a just-removed game is a primary use case. |
| In-app "Add game" dialog | Hand-editing JSON was too high a barrier for the app's one job. |
| A save-vs-backup comparison on every row | It turns backup and restore from gambles into decisions. |

## Catalog and configuration

| Decision | Why |
|----------|-----|
| The catalog file (`games.json`) is the entire configuration — no `settings.json` | `backupRoot` belongs to the catalog, not to the machine: pointing the app at another catalog brings its backup folder with it. No genuinely machine-level setting exists yet. |
| The catalog path can be passed on the command line; a relative `backupRoot` resolves next to it | One exe can drive any number of catalogs, and a portable setup survives a changing drive letter. |
| An absent catalog is seeded with a template; a malformed one is reported and never touched | Absent and broken are different situations — overwriting a broken catalog would destroy something the user wrote by hand. |
| JSON, with forward slashes accepted in every path | Doubled backslashes are JSON's one real hand-editing hazard; accepting `/` removes it. |
| v2.0: a save is refused when the catalog file changed since it was loaded, and the catalog is reloaded (D-01, D-02) | The catalog is edited by hand while the app runs. Refusing and reloading cannot silently merge two states, which re-applying the user's change onto the fresh file could. |
| v2.0: the first write of a session keeps the old file as `<name>.bak`, written through a temp and a rename, and no `.bak` means no write (D-03 to D-05) | The rewrite drops comments, so the file as the user had it must survive somewhere. It is copied once per session so the `.bak` holds the state before the session, and a crash cannot leave a half-written copy. |
| v2.0 (amends D-03, 2026-12-11): the safety copy is made once per adopted on-disk version, not once per session. A reload that adopts bytes the session did not write resets it, so the first write after it writes a fresh `.bak` of that version | The phase goal is that a hand edit is never lost. With one copy per session, a hand edit made mid-session, adopted by the reload that follows a refused save and then rewritten without its comments, existed in no `.bak`. A reload that finds the session's own bytes does not reset it, or the next write would replace the pre-session file with the app's own output. |
| v2.0: every save is refused while the load reported damaged entries (D-06); a malformed catalog is never written (D-07) | A rewrite drops the entries that failed to load, which is a lost hand edit. The changed-file check runs first so a fix made in the editor gives a reload, not a stale refusal. |
| v2.0: a missing or unreachable catalog folder is reported, never created or seeded (CAT-02) | A path on a disconnected drive is the user's catalog; starting empty somewhere else would hide it. |
| v2.0: one copy per user, a `Global\SavegameBunker.<SID>` mutex, and a notice through the one `MessageBoxW` file (OD14, OD25, OD22) | Two copies would race on the catalog and the save folders. The per-user SID keeps users apart, and access denied counts as running because an elevated copy owns the mutex. No window exists yet, so the notice cannot use the WPF message box. |

## Backup and restore

| Decision | Why |
|----------|-----|
| The backup folder is whatever the user chose, including one on the saves' own disk — no warning | Same-disk backups still cover deletion, corruption and bad patches, which is how saves are actually lost. A warning about a deliberate choice is noise. |
| Volume type is never a rule (`DriveType.Removable` included) | External USB SSDs and HDDs report as `Fixed`. Volume type only picks a starting folder for the picker. |
| The free-space check is advisory, never a gate | Same reason as above: the destination is the user's call. |
| Every restore first takes an automatic safety backup, as an ordinary backup | Restore becomes recoverable through the existing backup path instead of a second mechanism. |
| Restore order: safety backup → extract to a temp sibling → move the old folder aside → rename the new one in | Deleting the current saves is only defensible because the step before it put them in the backup folder. The order must not change. |
| v2.0: the backup root, an archive folder and a save folder may not be equal, inside or contain one another, compared on resolved paths with a time limit (OD1, CAT-03, CAT-04) | v1's exclusion by location and name needed nine review passes. Refusing the layout removes the class; resolving first makes junctions, `subst` and 8.3 names compare right; the time limit keeps a dead share from freezing the app, and Unknown fails closed for actions only. Same-volume layouts stay allowed. |
| v2.0: every archive carries `.savegamebunker/manifest.json` at a reserved path, with the game's files at the archive root, and backup never packs that folder (OD12, BAK-01, BAK-04) | The manifest holds each file's length, source time and SHA-256, so reuse, verification and status need no ZIP entry times (two-second DOS resolution). A reserved path keeps the v1 layout, so a manual restore from Explorer is not one level deeper for a collision no game is known to cause. Verification re-reads every entry against the manifest, because .NET 10 does not check an entry's CRC-32 on read. |
| v2.0: an unchanged game gets "Already backed up" and no new archive, decided only by full SHA-256 equality with the newest complete v2 archive; "Back up anyway" skips that check alone; online-only OneDrive files are downloaded and hashed (OD8, OD18, BAK-06, BAK-07) | A matching time and length proves "changed" but never "same", and a placeholder's length says nothing about content. The override covers a user who wants a second copy, and it still verifies the new archive (the BAK-07 reading is a planner default, owner to confirm). |
| v2.0: new archives never get a `-pre-restore` name (OD15) | The file name is the only statement of what an archive is; a safety copy is an ordinary backup and the restore result names it. v1 names stay listed and restorable. |
| v2.0: a content proof is remembered for the session, keyed by path, length and last-write time (OD24) | The row, the bulk summary and the startup reminder then agree. One re-check per launch is cheaper than a persisted claim that could outlive a change. |
| v2.0 planner default, owner to confirm: status compares the manifest's last-write time exactly (A1), and "not fully checked" counts as needing a backup (A8) | A false "changed" costs one Backup press; a tolerance could call a same-length edit up to date. A status that cannot see part of the data must not tell a bulk run to skip the game. |
| v2.0 planner default, owner to confirm: reuse is decided only against the newest archive, and only if it is a complete v2 archive (D-R1) | A newer `-partial` or legacy archive always leads to a new complete archive, so status never keeps saying "last backup partial" and a bulk run does not loop. Searching back for the newest complete v2 archive is a one-condition change. |
| v2.0: archive entry names are written as explicit UTF-8, and the compression level stays Optimal, measured on synthetic data (A2) | Explicit UTF-8 keeps names identical on every host. Fastest met the speed rule only on incompressible data; the owner may re-run the measurement on real saves. |
| v2.0 (amends ARCH-07, 2026-12-11): one name-equality rule for save files and for our own archives: ordinal and case-insensitive, with no Unicode normalization folding (WR-07) | NTFS stores UTF-16 names and folds case only, so `é` (U+00E9) and `e` plus U+0301 are two files and both extract. Folding them into one name reported the second as unreadable, so the game was always `-partial`, its status was permanently "not fully checked" and the restore safety copy refused with `SaveFilesUnreadable`: a real file lost from every backup. The same rule now applies to the walker, the archive writer and verifier, the manifest and the diff, so an archive holding both names verifies. Traversal, reserved names and every other untrusted-archive check are unchanged. |
| Per-row backup/restore is blocked while a bulk operation runs | A row action could otherwise run concurrently with the bulk run on the same files. |
| A save folder the scan cannot fully read says so on its own row | Backup already warns about unreadable paths; a row whose count silently skips them would let Scan and Backup disagree about completeness. It is a per-game fact, so it goes on the row, not the status line that outcome messages own. |
| A row's in-progress chrome (ring / determinate bar / restore bar) lives in the Status column, not Actions | A running backup or restore is a status fact about that row, not an action to trigger. The Actions column keeps only the Back up / Restore / overflow buttons, which `RowActionButton` already collapses while the row is busy. |
| The Actions column is 128px wide, with 1px gaps between its three buttons | 104px (3×32px icons + 8px slack) measured too tight at `MinWidth` (1000): the overflow button's right edge rendered outside the window. 128px leaves real margin; the 1px gaps keep the three icon buttons from reading as one fused block. |

## Build and dependencies

| Decision | Why |
|----------|-----|
| Exactly two shipped packages: WPF-UI and CommunityToolkit.Mvvm | No DI container, logging, serialization or auto-update framework. The rule protects control-flow readability; a theme dictionary and an MVVM source generator do not threaten it. Build-only analyzers (`PrivateAssets="all"`, never in the output) were allowed by OD3 in v2.0, because a ban list is enforced at compile time and ships nothing. |
| Self-contained single-file exe, trimming off | "Another Windows 11 user runs it with no setup" is the success metric. WPF-UI resolves resources reflectively, so a trimmed build would fail silently at runtime. |
| An xUnit suite, although the spec never asked for one | Filesystem flows with hand-rolled path and archive handling cannot be re-checked by hand on every change. It runs on `windows-latest` and `ubuntu-latest` for every push to `dev/refactoring` and `main` and every pull request, and before every release, which is only built after it passes. The Linux leg (ARCH-06) proves the portable engine on the OS it does not ship on, so a host assumption cannot hide. |
| v2.0: the acceptance suite does not reference the App project; Windows-only path spellings are proven in App.Tests | The acceptance suite runs on Linux too, and a WPF project reference would end that. The spellings only the Windows canonicalizer can resolve (junction, `subst`, 8.3, loopback share) are asserted through `AppComposition.CreateEngine().Layout`. |
| Keyboard shortcuts route through the same commands as the buttons | One implementation for keyboard and mouse, so the two cannot drift apart. |
| The toolbar's Help button became About (rightmost), with a user-guide link inside it | A version/build-date/credits window is the conventional home for "what is this build, who made it, where's the manual" — bundling Help into it instead of keeping two separate buttons. The build date is an `AssemblyMetadataAttribute` stamped by an MSBuild `ItemGroup` at compile time (no new package), read back via reflection. |
| MainViewModel is a composition root over sealed coordinators | Bulk runs, the status sweep and per-row backup/restore each live in an internal sealed class with no WPF type, newed in MainViewModel's constructor like GameActions and CatalogSession — no DI container. Bound state and every `Progress<T>` stay in the view model, which runs on the UI thread: a coordinator that built its own `Progress<T>` could report from a worker thread into a bound property. |

## Open

| Decision | Status |
|----------|--------|
| Follow the Windows High Contrast palette | Works for dark contrast schemes. A light contrast scheme still renders the window dark, because WPF-UI applies one fixed dark high-contrast dictionary. |
