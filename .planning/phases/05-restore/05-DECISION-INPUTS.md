# Phase 5: decision inputs for the planner

Written 2026-12-12 before planning, on the owner's delegation ("decide to the best of your
knowledge"). The owner chose to plan without `/gsd-discuss-phase`. Every item below is a default the
plan adopts unless research shows it is wrong. If the plan departs from an item, it says so and
gives the reason. Each item cites the evidence that was checked in the repository.

## A. Contradictions found in review

### D-01 "Put old saves back" has one mechanism: trash rename first
- Evidence: `06-UI-SPEC.md:352` rolls back from the safety archive. ROADMAP Phase 5 Process says that
  "volume not found" must not disable the action, which only works if the action can draw on the aside
  `old` folder. Spike `f9d07f6` (after the last UI-SPEC commit `e8b4625`) measured that a failed aside
  delete leaves a half-deleted folder under its old name (`docs/wiki/pitfalls/folder-swap-on-windows.md`).
  `PITFALLS.md` M-07 is already corrected. `STATE.md` (Phase 5 plan notes) recommends the trash rename.
- Decision: before the aside folder is deleted, rename it to `<name>-restore-trash-<operationId>`. A folder
  still named as `old` is therefore always complete. "Put old saves back" uses `old` while it exists
  under its old name. Otherwise it uses the safety archive, and then only when that archive is
  readable and verified. A `trash` folder is never a source; recovery only finishes deleting it.
- The recovery state table gains the `trash` dimension: rows for live+trash, live+old+trash (not
  reachable, so classified unknown and preserved) and trash alone.
- Silent cleanup under OD19 / RST-09 applies to live + old (matching ids, verified safety archive) and to
  live + trash (matching ids). Both only delete.
- Order change to document: CLAUDE.md "Restore order (v2.0)", SPEC.md, `docs/wiki/invariants/restore-ordering.md`
  now read "... move the new one in, rename the aside folder to trash, delete it".

### D-02 `RestoreRequest` and `RestorePrompt` take `StoredArchive`
- Evidence: `src/SavegameBunker.Core/Restore/IRestoreEngine.cs:15,20` take `ArchiveName`.
  `src/SavegameBunker.Core/Backup/StoredArchive.cs:6-8` says a hand-renamed `.zip` has no `ArchiveName`
  and must still be restorable (BAK-11). The Phase 2 remark "adds no second request shape" is about the
  journal, not about how an archive is identified.
- Decision: deliberately change the type to `RestoreRequest(GameId Game, StoredArchive Archive)`. The
  acceptance `IRestoreDriver` already uses paths, so its contract does not change. Update the
  doc comments.

### D-03 Retry set: a separate set for folder moves, plus a recording test on windows-latest
- Evidence: `PhysicalFileOperations.cs:37-40` holds only 0x20 and 0x21. The shared `RetryOnLockAsync`
  (`:349`) wraps file move, copy-open, folder move and tree delete (`:103,:118,:156,:188,:192`). The spike
  measured 0x80070005 as an `IOException` at once for any open file in the folder. The filter catches
  only `IOException` (`:339,:363`), so an ACL denial thrown as `UnauthorizedAccessException` is never
  retried.
- Decision: `MoveDirectoryAsync` gets its own set {0x05, 0x20, 0x21}. The shared set stays {0x20, 0x21}.
  Delete keeps the shared set (the spike measured 0x20 on delete).
- The spike is not a complete measurement: it did not run ACL deny on the parent, and it skipped the
  directory symlink (no privilege). Before the classifier is fixed, add a recording test (a test, not a
  guard or lint, because of the tooling freeze). It runs on `windows-latest` and logs the exception
  type and HResult for each of these: an open FileStream inside the folder, a child process whose cwd is
  inside, an ACL deny on the parent, and a directory symlink as the save folder. Its output is pasted
  into the plan's evidence before the classifier task closes.

## B. Mismatches with `06-UI-SPEC.md` that Core must resolve

### D-04 Status after a restore never reads "Changed"
- Evidence: UI-SPEC §3 (line 153) wants "Backed up · restored the 25 Nov backup just now", never "Changed".
  `StatusEngine` compares only against the newest archive (`StatusEngine.cs:98,138`). After a restore,
  the newest archive is the safety copy, which holds the saves from before. The live files then match
  an older archive, so the status would read "Changed", even after a restart.
- Decision: when live content does not match the newest archive, status checks the manifests of the
  other complete v2 archives, newest first, at the same metadata level. RST-03 sets the last-write
  times from the manifest, so an exact match is cheap and certain. On a match the verdict is up to date,
  and it carries a reference to the archive that matched. This holds across restarts and needs no
  marker file. The planner measures the cost, which is one manifest read per archive, read only on a
  mismatch, and may cap it with a stated reason. OD24 (proven-equal for the session only) is
  unaffected.

### D-05 `RestorePrompt` carries what the confirmation dialog shows
- Evidence: UI-SPEC §9 "Confirm restore": a warning when the current saves are newer ("undoes everything
  you played since … (14 days)"), the backup's date, age and size, and the folder that gets replaced.
- Decision: `RestorePrompt` carries the `StoredArchive` (date, size), the resolved save folder, and the
  last-write time of the live saves (null when there are none). The UI computes "newer by n days" from
  these. There is no prose in Core.

### D-06 The note "your saves from before the restore" is session-only
- Evidence: UI-SPEC §6 shows this note on a backup row. OD15 rules out an archive kind or manifest flag.
- Decision: the note comes from `RestoreRestored.SafetyCopy` within the session only, following the
  OD24 precedent. No manifest field is added. Listed as a UI-SPEC follow-up (section E).

### D-07 Journal contents serve the recovery dialog without reading the catalog
- Evidence: UI-SPEC §9 recovery, "what happened, when" and "Puts the 25 Nov backup in place". RST-07
  says recovery never re-resolves the catalog.
- Decision: the `RestorePlan` journal records the operation id, start time (UTC, from `TimeProvider`),
  the game id, a snapshot of the display name, the save folder as recorded, its resolved target, the
  chosen archive's path and TakenAt, the safety archive's path (or none), `LiveExistedBefore`, and the
  staging, aside and trash names.
- "Open folder" opens the save folder if it exists, otherwise its parent, where the staging, aside and
  trash siblings are. Core exposes that path in the recovery state, and the UI does not derive it.

### D-08 Every engine case the UI must word is a typed result
- Evidence: UI-SPEC has no copy for "restored with a leftover" (`RestoreRestored.LeftoverPath`, RST-12),
  for the startup report of v1 leftovers (RST-10, and it is missing from start-up order §12.5), for a
  restore failure (the title "Failure with a fix" reads "can't be backed up"), or for `RestoreStopped`.
- Decision: Phase 5 delivers all of these as typed results with parameters, including a startup
  leftovers report type listing paths and kinds. Phase 7 writes the copy. They are listed as UI-SPEC
  follow-ups.

### D-09 Bulk restore is out of Phase 5 scope
- UI-SPEC "Restore newest backups…" (Skip this game · Cancel all) is a UI loop over one
  `RestoreAsync` per game (Phase 7/8, APP-03). Phase 5 adds no bulk restore API. The plan states the
  scope boundary.

## C. Expected problems found in this review

### D-10 `legacy/` stays until Phase 9 (owner decision, 2026-12-12)
- The owner moved the deletion of `legacy/`, `V1Driver` and `Acceptance.V1` from Phase 5's last commit to
  Phase 9 (cutover). ROADMAP (Phase 5 criterion 5, the exit table, Phase 9 criterion 4) and CLAUDE.md are
  updated accordingly.
- Why: the deletion would have taken `release.yml` (`:57,:80,:104` publish `legacy/`) out of service and repointed
  it to an unfinished App, removed the v1 oracle that Phases 7 and 8 still compare against, and dragged
  test.yml (`-MinV1Results 1`, V1 job, cache keys), the sln, CLAUDE.md's catalog line and legacy-only App test
  facts into a restore phase. All of that now happens once, in Phase 9.
- Phase 5 exit: the whole acceptance suite passes on `V2Driver` with zero pending and none failed; `V1Driver`
  keeps passing what it passed (OD17 and the other decision skips unchanged). Phase 5 plans contain no
  deletion plan. Research recommendation "plan 05-10 retires legacy" is withdrawn.
- `legacy/` stays frozen: no edit to it in Phase 5. One exception: `legacy/CLAUDE.md`, the v1 architecture notes
  moved out of the root CLAUDE.md on 2026-12-12; it is guidance only and changes no v1 code or behaviour.

### D-11 The journal root is injected, so recovery tests run on Linux
- Evidence: RST-06 fixes `%LOCALAPPDATA%\SavegameBunker\journals\`. The Core tests and the V2 suite are
  portable (CLAUDE.md). `KnownFolders` is App-only.
- Decision: `EngineServices.Create(...)` takes the journal folder. App passes the
  `%LOCALAPPDATA%` path. Tests and `V2Driver` pass a temp folder. The fresh-process recovery drill
  uses the same parameter.

### D-12 Phase 7 waits for the state table before building the recovery cards
- Phase 7 may build the rest of the shell against the fake engine. It does not commit the recovery cards'
  descriptions or visibility rules to XAML until this plan's recovery state table exists. The
  plan records this as a cross-phase note for STATE.md.

## D. Carried constraints
- Tooling freeze (v2.0 from Phase 3): no new guards or lints. Progress is measured in passing `_V2`
  results. Tests are allowed.
- OD13, OD15, OD17, OD19 and OD20 as in `MILESTONE-CONTEXT.md` §6. RST-08 (the prompt UI) is Phase 7.

## E. UI-SPEC follow-ups (not edited in Phase 5; listed for Phase 7)
1. §9 recovery card "Put old saves back": the description depends on D-01. It uses the old folder while
   complete, otherwise the verified safety archive. Visibility comes from the state table.
2. §6 backup-row note: session-only (D-06).
3. Missing copy: restored with a leftover, startup report of v1 leftovers (and its slot in §12.5), restore
   failure title, safety copy stopped the restore (D-08).
4. §14 open item "Open folder": resolved by D-07.
5. §3 post-restore status: backed by D-04.

## F. Copy and placement for the UI-SPEC follow-ups (owner, 2026-12-12)

The owner approved the texts and rules below. Phase 7 moves them into `06-UI-SPEC.md` before it builds
the surfaces; Phase 5 edits no Phase 6 file. ‹…› marks a value filled in at run time.

| Case | Text |
|------|------|
| Restored with a leftover (RST-12) | InfoBar: "‹game› was restored. A folder from this restore is still at ‹path›. It may hold saves that are in no backup, so check it before you delete it." · Open folder |
| Leftover found at startup (RST-10) | InfoBar: "A folder from an earlier restore of ‹game› is still at ‹path›. SavegameBunker left it as it is. It may hold saves that are in no backup, so check it before you delete it." · Open folder |
| Restore failure | Title: "‹game› couldn't be restored" |
| Restore failure with `RecoveryPending` | "The restore of ‹game› didn't finish. SavegameBunker will ask what to do at the next start." |
| `RestoreStopped` | Title: "‹game› wasn't restored". Body: "Your current saves couldn't be backed up first, so nothing was changed. ‹reason›" |
| `KeepFolders` | "Keep the folders and stop asking": "Leaves every folder where it is." |
| "Finish restore" card when the old folder is kept | "Puts the ‹date› backup in place. Your old saves stay in a separate folder." |
| `SavesChangedDuringRestore` | "The saves of ‹game› changed during the restore, so your old saves were put back. Close the game, then try again." |
| `JournalFolderUnavailable` | "SavegameBunker couldn't check ‹path› for interrupted restores, so it didn't start this one. Nothing was changed." |
| `ArchiveGameMismatch` | "This backup belongs to another game, so it wasn't restored. Nothing was changed." |
| Links inside the save folder (restore prompt) | "This folder contains links. Restoring removes them, but not the files they point to." |

Rules:
- Leftovers, from this session or found at startup, show as an InfoBar (Severity=Warning) in the detail
  pane of the game concerned, never as a startup dialog. §12.5 therefore keeps its three entries. Why:
  a dialog at every start would keep asking after the player chose "stop asking".
- §9 recovery: the sentence "Your saves from before the restore are safe …" appears only when the
  safety archive was fully verified (RST-08, `PreviousSavesAreSafe`).
- §9 recovery: "Put old saves back" uses the old folder while it is complete, otherwise the verified
  safety archive (E1, D-01).
- §9 recovery: `KeepFolders` is a link below the command cards, the least prominent choice.
- §9 recovery runs as a `Recovery` item in the operation queue: other actions are disabled meanwhile
  and the progress is in the verdict band.
- §6: the note "your saves from before the restore" lasts for the session only (D-06).

Open: the links text needs a note from the Core walker, which no Phase 5 plan adds. Phase 7 plans that
Core change together with the text, or leaves the text out.

## G. Other UI-SPEC mismatches (owner, 2026-12-12)

Found by comparing `06-UI-SPEC.md` with REQUIREMENTS, MILESTONE-CONTEXT and the Core code. The owner
approved the direction of every item; the literal texts are drafts Phase 7 may polish. **None of this is
Phase 5 work.** Phase 7 (Phase 8 for Find games) moves it into `06-UI-SPEC.md` before building.

### Contradictions, settled
- **G1 Startup state (§12.1, §12.5; F2, APP-09).** The reminder has no once-per-day limit: it asks at most
  once per launch, as v1 did (BHV-UI-024). The last selected game counts as window state. `settings.json`
  gets no other new entry.
- **G2 Overlap InfoBar (§6, §9; APP-07).** It names both paths: "‹game›'s save folder ‹path› contains your
  backup folder ‹path›, so a backup would copy your backups into themselves." (or "is inside").
  **Change save folder…** is the one guided fix; "Choose another backup folder…" becomes a link.
- **G3 "Back up anyway" (§8; BAK-07).** Added to the context menu and the ⋯ menu; the snackbar action stays.
- **G4 Restore without a safety copy (§9).** When there was nothing to protect, the snackbar reads "Restored
  ‹game› from ‹date›." and the confirm dialog says "There are no current saves to back up first."
- **G5 Times and sizes (§12.3).** The spec wins. `RelativeTimeFormat` and `SizeFormat` change to it, with
  their tests and BHV entries in the same commit.

### Missing states and copy
- **G6 `NotFullyChecked` (§3; BAK-09).** New row: list "Not fully checked" (warn), detail "Not fully checked ·
  last backup ‹2 days ago›", group "Needs you", not counted as backed up. It also occurs when no v2 archive
  has a readable manifest, so the text does not blame the save folder.
- **G7 `SaveFolderState.PathError` (§3).** Shown as Attention, never as "No saves yet". InfoBar: "Can't find
  this game's save folder. Its path doesn't work on this PC." · Change save folder…. The App tests
  `Save.State` before the verdict, because the verdict is `NoSaveData` there too.
- **G8 `LayoutUnknown` (§3, §6).** Group "Can't check right now", Back up and Restore disabled. InfoBar: the
  `Error_LayoutUnknown` text · Check again. G7 wins when the template itself does not expand.
- **G9 Partial backup (§4, §6, §9; BAK-08).** Snackbar: "Backed up ‹game›, but ‹3› files couldn't be read."
  The bulk result gains "· ‹1› incomplete". The detail pane lists at most five paths, then "and ‹n› more".
- **G10 Games list not loaded at all (§9, §12.5 step 2; CAT-01, CAT-02).** Title "The games list couldn't be
  loaded"; body from `Error_CatalogMalformed`, `Error_CatalogUnreadable` or `Error_CatalogFolderUnavailable`.
  Buttons: Open games list (malformed only) · **Close**. The window then shows this message with Refresh in
  the centre, not the first-run screen, and Add game and Find games stay disabled.
- **G11 Unparsable `settings.json` (§9; APP-09).** Snackbar: "The settings file couldn't be read, so default
  settings are used. The file was left as it is." · Open folder
- **G12 End of a backup-folder copy (§9).** Snackbar: "Copied ‹14› backups to ‹new›. The originals are still
  in ‹old›." With problems, a dialog "Some backups weren't copied": the counts, each archive with its
  reason, "The originals are still in ‹old›." Buttons: Use new folder · **Keep current folder**.

### Core does not deliver what the UI shows
- **G13 Notes (§6, §12.9).** The note the user types is cut from v2.0 (a new catalog field, no requirement);
  it is in WISHLIST. The computed save-folder notes stay, because FI-027 is active (BHV-UI-016, BHV-UI-058):
  unusually large, and paths that could not be read. `SaveSummary` already carries both.
- **G14 Find games (§9, §10).** `ScanHit` gains the newest write time and `ScanAsync` a progress report. The
  reason "needs administrator rights" is dropped: the scanner has no such rule.
- **G15 Copying backups (§9).** Relocation reports archives done and total, and `OperationKind` gains a value
  for it, so "something runs" covers the copy.
- **G16 "n files couldn't be read" (§3).** Status passes on the number of skipped paths from the newest
  partial archive's manifest. A v1 partial archive has none: "Last backup was incomplete" without a number.

### Copy offer, settled
- **G17 When the copy is offered (§9; APP-08, BAK-15).** The app offers the copy whenever the new root lacks
  at least one archive of the old one, compared by game and file name. So a cancelled or incomplete copy
  can be resumed by choosing the folder again. A same-named archive with other contents counts as present:
  it is never overwritten, and it must not bring the offer back every time. Nothing is offered when the
  old root is gone. This replaces "or the new root already holds archives" in ROADMAP Phase 7.
