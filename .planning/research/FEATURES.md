# Feature Research

**Domain:** Windows PC game-save backup tool (desktop, local-only, ZIP archives), milestone v2.0 rebuild
**Researched:** 2026-12-07
**Confidence:** MEDIUM. Peer-tool behaviour (Ludusavi, restic, Kopia, Duplicati, File History) is sourced from
docs, changelogs and forum threads. UX-copy conventions (Windows copy dialog, git rebase, single-instance
raise) come from general knowledge and are marked as such. GameSave Manager has no public docs for restore
prompts, so nothing is claimed about it.

Scope: only NEW or CHANGED v2.0 behaviour. Locked decisions OD1-OD17 and the rejected list (MILESTONE-CONTEXT
§7) are taken as given; nothing here re-argues them. Items already shipped in v1 (catalog, scan, bulk select,
search, startup reminder, Ctrl+B/R) appear only as dependencies.

## How comparable tools behave (evidence base)

| Tool | Relevant behaviour | Confidence |
|------|--------------------|------------|
| Ludusavi | Creates a new backup only when saves changed; scan results carry a change status (new / updated / unchanged / unscanned) and can be filtered by it; preview before backup; per-game backup history file; its "validate" button checks that the history file parses and that declared files exist, **not content hashes**; refuses to back up a game whose history file is unreadable instead of deleting old backups; modifier-click skips confirmation; `--ask-downgrade` guards against restoring an outdated backup; per-file error messages | MEDIUM (docs + changelog) |
| restic | `check` is structure-only by default; `--read-data` / `--read-data-subset` read content; a plain `check` can pass while a restore fails on bit rot; `backup --skip-if-unchanged` creates no snapshot when nothing changed, but files rewritten with identical content still produce one | MEDIUM |
| Kopia | `snapshot verify` checks blob existence by default; content check only with `--verify-files-percent`; runs in routine maintenance | MEDIUM |
| Duplicati | Tests a small sample (default 1 fileset) after every backup; full remote verification is opt-in | MEDIUM (forum posts) |
| Windows File History | Protection-status API: "protected until" date, a "degraded" reason set (no write permission, target full, local cache full, too many changes), running flag. Switching drives prompts "move existing backups?" yes/no; "no" leaves old backups where they are | MEDIUM |
| robocopy / rsync / Akeeba | No overlap guard in robocopy docs (the user excludes with `/XD`; `/MIR` purges the destination, which is the destructive edge). Akeeba excludes its own output folder automatically and tells users not to back up the folder it writes to | MEDIUM-LOW |
| Single-instance desktop apps | Named mutex detects a second launch; the second process raises the first window (`SetForegroundWindow`, restore if minimised) and exits. Focus can fail across elevation levels | MEDIUM |

Key takeaways that shape the lists below:

1. No peer persists per-file content hashes in a player-openable archive and verifies them later; Ludusavi's
   validation is names-only. A hash-backed "verify this backup" is a real differentiator for this audience.
2. Every mature tool treats "nothing changed" as a successful, quiet outcome, never as a warning.
3. Peers that overwrite user data confirm in the user's vocabulary (game, date, direction), default to the
   safe button and name the safety net.
4. Peers resolve overlap by silently excluding (Akeeba, v1). Refusing with a guided fix (OD1) is stricter
   than the field; the quality bar is the explanation, not the refusal.

## Feature Landscape

### Table Stakes (users expect these)

| Feature | Why expected | Complexity | Notes / dependencies |
|---------|--------------|------------|----------------------|
| "Nothing changed" is a calm success: "Already backed up, nothing changed since <time>" | Every peer treats it as normal. A warning or error dialog teaches users the app is broken | LOW | Non-modal (status line / snackbar), not a dialog. In bulk runs aggregate: "4 backed up, 2 already up to date", never one line per skipped game. Depends on C4 |
| "Back up anyway" in the row menu | Users distrust any tool that refuses to act; Ludusavi offers force-style overrides | LOW | OD8. Result copy must differ: "New backup created (nothing had changed)". Skips reuse only, never verification |
| Skip decision is content-based, not timestamp-based | restic users hit "program rewrites identical files, tool keeps creating snapshots"; games rewrite saves on exit | MED | C2/C4 hash equality already fixes the skip itself. See Gap G1 for the status and reminder side |
| Cancel button on any operation longer than ~1 s, with an intermediate "Cancelling..." state | Windows copy dialog and restic taught this; cancel that appears to do nothing gets clicked repeatedly | MED | Depends on D4/E1. Cancel is a calm outcome, not an error: "Cancelled. Nothing was written." (no `.zip` or temp left behind) |
| Cancel in bulk keeps finished games finished | Users expect partial progress to stand and the summary to say so | LOW | "3 of 6 backed up. Cancelled before the rest." Depends on E1 |
| Cancel is unavailable (disabled with a reason) during the restore swap | A cancel that cannot be honoured must not look available | LOW | D4: stage boundaries only. Label: "Can't cancel while replacing saves" |
| Progress shows phase, bytes and a smoothed throughput | Windows copy dialog and restic show speed; "working" must never read as "hung" (§5 criterion) | MED | Phases named in player words: "Checking what changed", "Writing backup", "Checking the backup". Smooth MB/s over a 2-5 s window; show ETA only after warm-up, or omit it. Hold back the progress UI for ~0.5-1 s so small saves do not flash. Throttle reports to ~10 Hz. Depends on D4 `IProgress`, Core cannot touch the UI |
| Restore confirmation names game, backup date, save folder, direction of change, and the safety net | v1 already does; peers (Ludusavi downgrade guard) show direction | LOW | See "Restore confirmation copy" below |
| Plain-language reason for every blocked row (overlap, unreachable folder, unreadable file) | Overlap is a new refusal; an unexplained greyed button is the failure mode | MED | F1. Name both colliding paths, say which to change, offer one primary fix action |
| Interrupted-restore prompt on next start, with only safe actions, deferrable | Word, git (`rebase --continue/--abort`) and Windows Update set the pattern: say what happened, offer finish or roll back | MED | D2. Needs a third non-destructive choice, see Gap G3 |
| Distinct status for "can't tell" vs "not backed up" | File History separates "drive disconnected" from "not protected"; v1 already has "Backup folder unavailable" | LOW | An offline backup folder must never count as protected in the summary |
| Per-row state text plus icon, never colour alone | Basic usability; the plan already defers screen-reader and High Contrast work, so colour-only would leave nothing | LOW | Status vocabulary below |
| Overall summary line on the main window | Named in E5 findings; File History and every sync client lead with an overall state | LOW | Counts come from the same status sweep; no new data |
| Filter by state (needs backup / never backed up / needs attention) | Ludusavi filters scan results by change status; with 100 games a flat list hides what matters | LOW | Extends existing search; summary segments can double as the filters. Depends on E2 row-list view model |
| Single-instance second launch does something visible | Silent exit looks like a crash; users double-click the icon again | LOW | OD14 says "says so and exits". Also raising the first window is the universal companion, see Gap G5 |
| Changing the backup folder never touches originals; the result says where the old archives are | File History: "no" leaves old backups in place | LOW | F4. Message names the old folder and how to switch back |
| Errors say "close the game first" for locked files | Peers and v1 do; the limit is documented | LOW | Copy only |

### Differentiators (competitive advantage)

| Feature | Value proposition | Complexity | Notes / dependencies |
|---------|-------------------|------------|----------------------|
| "Check this backup" (hash verification on demand) in the restore picker and row menu | Nobody in the game-save space verifies content hashes after the fact; Ludusavi checks names only. restic users learn the hard way that structure checks pass while restore fails | LOW-MED | Only needs `ArchiveVerifier` (already planned for D1/F4) plus a button and result copy. Does not need the live save folder (C3). Result lives in the session; do not persist a "verified" badge (it would need new state and go stale) |
| Content-hash skip that ignores timestamp-only churn | restic's `--skip-if-unchanged` still snapshots when a program rewrites identical files; hash equality does not | MED | Already C2/C4. Mention in README as the headline benefit: far fewer duplicate archives without retention rules |
| Restore preview from the same `Diff` | Ludusavi's preview mode is popular; the manifest makes it nearly free: "12 files will be replaced, 3 of your files are not in this backup and will be removed, 2 will be added" | LOW-MED | Reuses C2 `Diff(live Snapshot, manifest)`. Optional line in the confirmation. Skip it if the walk is slow on huge folders, never gate the restore on it |
| Restore result names the safety archive and how to undo | File History and Ludusavi leave the user to find it. v2 already knows it (C4) | LOW | "Your previous saves are in the backup from 14:02. To undo, restore that one." Deep link into the restore picker is a nice extra |
| Verified safety-copy reuse ("Reused") | Faster restore with no duplicate archives, and still proven readable | MED | C4, already planned. User-facing copy must stay simple: "Your current saves were already backed up (14:02)" |
| Guided overlap fix | Stricter than the field (Akeeba, robocopy only exclude), so the fix flow is the product | MED | F1/F4. Primary action "Choose a different backup folder"; secondary "Show me why" |
| Hash-aware migration copy | File History copies blindly. Verifying every copied archive makes a root change trustworthy | MED | F4. Already planned; the copy count and size preview is the user-visible part |
| Progress that survives slow media (USB sticks, NAS) | Throughput display doubles as a diagnostic: a 2 MB/s figure explains a slow stick | LOW | Same plumbing as the progress row above |

### Anti-Features (commonly requested, problematic here)

None of these repeat §7. Each is recommended against for v2.0.

| Anti-feature | Why requested | Why problematic | Alternative |
|--------------|---------------|-----------------|-------------|
| Auto-recovery without asking after a crash | "Just fix it" | Violates the crash-recovery guardrail; state on disk may be ambiguous (live + old + new) | Prompt with safe actions only; unknown states preserved and reported |
| Typed confirmation ("type the game name") on restore | Feels safer | Friction on a flow the safety backup already makes recoverable; trains click-through anyway | Verb-labelled buttons, Cancel as default |
| Per-archive persisted "verified" badge or last-verified column | Looks reassuring | New persisted state that goes stale; implies the archive is still good today | On-demand check with the result shown now |
| Continuous or scheduled integrity scanning, "repair" or "heal" | restic/Kopia maintenance culture | Needs a background process (the tool is deliberately foreground-only) and a repair semantics the format does not have | On-demand check; on failure, "restore an older backup" is the repair |
| "Protected" claims that overpromise | Nice headline | The app deliberately does not warn about same-disk backups, so "protected" can overstate | Use "backed up" for per-row and summary, see status vocabulary |
| Second-launch dialog that blocks, asks a question or offers "open anyway" | Mirrors some apps | OD14 removed the reason to ever run two copies | Raise the first window, brief notice, exit |
| Progress ETA shown from the first second | Looks informative | Wildly wrong for the first seconds and for variable compression; erodes trust | Throughput always, ETA only after warm-up or not at all |
| Warn when the new backup folder is on the same volume as the saves | Common in other tools | CLAUDE.md/SPEC hard constraint, owner-locked (distinct from OD1 overlap) | None |
| Game-running detection that blocks backup | Players expect "close the game" enforcement | Needs process-to-game mapping data the catalog does not have; locked files already surface as a partial backup with a clear message | Keep "close the game first" in the locked-file copy |

## Status vocabulary: "is my save protected"

What players understand (File History and sync clients: one overall state, a last-success time, a reason when
degraded). Ludusavi's new / updated / unchanged is accurate but developer-flavoured. Recommended closed set
for UI-SPEC (names are proposals; the point is the set is closed, mutually exclusive and honest about
certainty):

| State | Player wording (proposal) | Meaning | Counts as backed up in summary? |
|-------|---------------------------|---------|---------------------------------|
| Current | "Backed up" + "<relative time>" | Metadata matches newest complete archive | Yes |
| Changed | "Changed since last backup" | Metadata differs from newest complete archive | No |
| Partial baseline | "Last backup was incomplete" | Newest archive is `-partial` | No |
| Never | "Never backed up" | Save data exists, no archive | No |
| No saves | "No save data yet" | Folder provably missing or empty | Excluded from the denominator |
| Unknown | "Can't check right now" + reason (backup folder not connected, unreadable files) | Cannot decide | No, and shown separately |
| Attention | "Needs attention" + reason (overlap, interrupted restore) | Blocked until the user acts | No |

Rules: (1) The summary is `backed up / games that have saves`, with a second segment for attention and
unknown, never a single green number that hides them. (2) "Backed up" is a statement about content, not age:
a game untouched for two years is current; show the last-backup time as a secondary line. (3) Word choice:
"protected" implies disk-failure resilience the app does not claim, so prefer "backed up" in labels. The plan
text says "4 of 6 games protected"; decide the word in phase 6 with this trade-off in mind.
(4) Never use "verified" in status text: status is a metadata comparison (C2 "provisional"), only a hash
check earns that word.

## Feature-by-feature expectations

### Archive manifest and later verification
- Expected: verify after writing (v1 and Duplicati do), and on demand with real content reads (restic
  `--read-data`, Kopia percent). Players expect one button, one plain result.
- Result copy: "All 214 files match." / "3 files don't match their saved checksums: <names>. This backup may be
  damaged. Older backups: <list>." Failure never deletes anything and always points at the folder, because the
  ZIP stays openable in Explorer.
- Fail-closed cases (malformed or unsupported manifest, C1) need their own sentence: "This backup was made by
  a newer version" vs "This backup's contents list is damaged". Both say that a manual restore from Explorer
  still works.
- .NET 10 does not check CRC-32 on read, so the manifest hash is the only content check; say so in docs, not
  in the UI.

### Skip-if-unchanged
- Table stakes and differentiators as above. Placement: bulk and single-row both hash with progress and
  cancel (C4); hashing time on big folders is the new cost, so the progress copy must say "Checking what
  changed" before it says anything else.
- Reminder interplay: see Gap G1.

### Crash recovery prompt
- Pattern: what happened in one sentence, what is safe, two or three clearly named actions.
- Prompt appears once per interrupted operation at startup, over the main window, before any queue work; the
  list is not interactive underneath until answered or deferred.
- Wording is outcome-based ("Finish restore" / "Put old saves back"), never mechanism ("rename aside").
- The "your previous saves are safe in <path>" sentence appears only when the safety archive was verified (D2,
  already specified).
- After the action: a result message naming what was done and where anything left over lives.
- Multiple journals: one prompt per game, in order, not a combined "fix all".
- v1 leftover `*.savegamebunker-restore-old-*` folders: report as information with "Open folder"; never offer
  delete in the first release (v1 never deleted them deliberately).

### Overlapping source and destination
- Field behaviour: auto-exclude (Akeeba, v1), silent recursion (careless robocopy/rsync), or destructive purge
  (`/MIR`). Refuse-with-explanation is rarer and safer, matching OD1.
- Copy: "Your backup folder (D:\Saves) is inside the saves of <game> (D:\Saves\Game). Backups would end up inside
  what they back up. Choose a backup folder outside your game saves." One primary button.
- Scope: affected rows blocked, others keep working; bulk runs skip blocked rows and say so in the summary
  rather than aborting.
- Same check at add-game time gets an inline error in the dialog, not a surprise at first backup.
- Do not offer "exclude it for me"; that re-creates the v1 exclusion machinery F1 deletes.

### Single instance
- Pattern: named per-user mutex (session-local name), second process signals or raises the first window,
  exits. Focus can fail when the first copy runs elevated and the second does not; the fallback is the notice.
- Notice text should name the catalog the running copy has open, since "two catalogs at once" is the one
  capability given up (OD14).

### Cancel during hashing and zip
- Hashing: cancel is free (nothing written). Writing: delete the staging file, say nothing was written.
  Verification after write: cancel deletes the unverified archive (it never became a backup).
- Intermediate "Cancelling..." state; buttons stay disabled until the queue is idle.
- Window close during an operation: offer "Cancel the operation and close", not just a refusal (v1 refuses).
  E4 already lists the test; the dialog copy is the gap.

### Restore confirmation copy
- Title: "Restore <game>?" Buttons: "Restore" and "Cancel", Cancel is the default. Not "Yes/No", not "OK".
- Body, in this order: what will be replaced (save folder path); which backup (exact date plus relative);
  direction ("your saves changed in the last 2 days, restoring undoes that", already in v1); the safety net
  stated as a promise ("Your current saves are backed up first. If that fails, nothing changes.").
- Order is OD13: this prompt comes before any write, so it must not claim a safety archive already exists.
  Do not mention `-pre-restore` or any file name (OD15). Name the archive only in the result.
- Bulk restore: keep v1's per-game confirmation in sequence; add "Skip this game" next to Cancel so a
  mid-sequence "no" does not abort the rest (check v1 behaviour in the feature inventory first).
- Legacy archive without a manifest: same copy, no file-level preview.

### Progress with throughput
- See table-stakes row. Single-row progress sits inline on the row; bulk adds an overall bar plus the current
  game. Final line keeps the figure: "Backed up 412 MB in 6 s (68 MB/s)". Useful as slow-media diagnosis.

### Changing the backup destination and migrating archives
- File History's pattern: after choosing, ask "Copy your existing backups to the new folder?" with counts.
  Show "3 games, 18 archives, 412 MB", the target's free space, and a Cancel.
- Decline path: one sentence naming the old folder and how to switch back (already F4).
- Common real-world case: the user already moved the folder in Explorer and then repoints. The old root is gone
  or empty, no copy is offered, archives simply list. The flow must not prompt in that case.
- If the new root already holds archives for a game (reuse of an old stick), do not offer to copy that game;
  existing archives list as-is.
- Copy is idempotent: re-running skips archives already present with matching content, never overwrites a
  same-named different archive, reports it. A not-enough-space result disables the copy offer (it is a
  precondition of the copy, not a backup refusal, so it does not touch the "honour the destination" rule).
- Cancellable, with progress and throughput like every other long operation.

### Main window at a glance
- Order of information: overall summary, what needs action, per-game state, last backup time. Reachability of
  the backup folder as one banner, not repeated on every row.
- One prominent primary action ("Back up N changed games") with the count; secondary actions grouped. The
  destructive Restore is visually quieter than Backup (E5 finding).
- Empty and first-run state: one sentence plus "Add game" and "Scan".
- Drop or demote low-value columns (file count, size) as E5 proposes; keep size available on hover or in the
  details row.
- Not recommended: charts, storage graphs, game artwork (needs network or launcher data, out of scope),
  tray icon and toast notifications (the app has no background presence).

## Gaps: things players expect that the plan lacks

Ordered by how likely they cause a defect or a bad first impression. None re-open a locked decision.

| ID | Gap | Why it matters | Suggested requirement shape | Complexity |
|----|-----|----------------|-----------------------------|------------|
| G1 | **Status stays "Changed" after a skip proved the content equal.** Games often rewrite identical saves on exit; metadata (mtime) then differs forever while hashes match. The user clicks Backup, hears "nothing changed", yet the row and the startup reminder still say "changed" | HIGH. Directly contradicts the "more accurate status" goal and re-nags on every launch | When a definitive equality check succeeds, remember it for the session (keyed by path, length, mtime) so the row, the summary and the reminder agree. Persisting across restarts needs a decision: either accept one re-check per launch or store the hint in a machine-level file. Also reword the metadata-level state to "may have changed" is not needed if the session memo exists | MED. Touches C2/C4 and E1 row state |
| G2 | No user-triggered content verification, although manifests make it cheap | Hashes nobody can use give the user nothing; peers' "validate/check" buttons are the standard place for it | "Check this backup" on archive rows and row menu; result copy for match / mismatch / manifest unreadable / legacy archive (names and lengths only, say so) | LOW-MED. `ArchiveVerifier` exists in the plan |
| G3 | Crash-recovery prompt has no non-committal choice | Users who just launched the app to do something else cannot defer, and "Open folder" is the first thing cautious players want | Third action "Not now" (journal kept, prompt returns next launch) and "Open folder"; in preserve-and-report states these are the only actions | LOW. Pure UI over D2's allowed-action set |
| G4 | Window close while an operation runs | v1 refuses; with Cancel available, refusal is a dead end | Close during an operation offers "Cancel and close" / "Keep waiting"; during the restore swap, "Keep waiting" only | LOW. E1/E4 |
| G5 | Second launch only shows a notice | Users double-click again because the first window is minimised or behind others | After detecting the mutex, signal the first instance to restore and focus; fall back to the notice. Name the catalog in the notice | LOW-MED. Needs a tiny IPC (named event) or `FindWindow`; keep it inside the "no new package" rule |
| G6 | Bulk run summary must distinguish backed up / already up to date / blocked / failed / cancelled | A single "Backed up all N games" was already called out as misleading in v1; skip and cancel add two more outcomes | Closing message with one count per outcome kind, expandable list per game | LOW. Typed outcomes (B2) already carry the data |
| G7 | Copy offer needs a defined collision and "already moved" policy | Real-world migration is usually done in Explorer first | As in the migration section above | LOW-MED. F4 |
| G8 | Result messages need "what now" links | After restore: undo path. After overlap block: fix button. After verification failure: open folder and list older backups | A single "Show in folder" / "Show backups" secondary action on result toasts | LOW |
| G9 | Error dialogs lack a route to the log | The log exists (G2 workstream) but is only in About | "Show details" opening the log folder on unexpected errors | LOW |
| G10 | Status vocabulary must be fixed before E5 finishes | Words drive layout; "protected" vs "backed up" changes the summary claim | Put the table above into UI-SPEC as a closed set with copy for each | LOW (decision), feeds E5 |

## Feature Dependencies

```
Persisted hashes in manifest (C3)
    -> Content-equality skip (C4)
         -> "Back up anyway" override (OD8)
         -> Status baseline for session memo (G1)
    -> On-demand "Check this backup" (G2)
    -> Hash-verified migration copy (F4)
    -> Restore preview via Diff (differentiator)

Cancellation token plumbing (D4, phase 2)
    -> Cancel on hashing / zip / bulk (E1 queue)
         -> Close-while-running dialog (G4)
    -> Progress with throughput (needs IProgress contract, phase 2)

Operation queue is the state (E1)
    -> Row blocked states (overlap, attention) and filters
    -> Summary counts and bulk outcome list (G6)

Overlap rule on resolved paths (F1)
    -> Guided fix (F4)
    -> Add-game inline rejection
    -> Re-check before every backup and swap

Restore journal and state table (D2)
    -> Recovery prompt (G3)
    -> v1 leftover-folder report

Single-instance mutex (F5) -> second-launch raise (G5)
                           -> removes cross-process catalog race (F3)

Existing v1 features affected: startup reminder (uses status; see G1), "Back up all changed" (must treat
skipped games as success), bulk select (per-game confirm), Ctrl+B/Ctrl+R (must route through the same
cancel-aware commands), search (extend with state filters).
```

## MVP Recommendation (v2.0)

Prioritise, in order:

1. Skip-if-unchanged with calm "already backed up" copy and "Back up anyway" (C4, OD8), together with the
   status baseline fix G1. Doing the first without the second ships a visible inconsistency.
2. Cancel with "Cancelling..." state, honest outcome copy and the close-while-running dialog (D4, G4).
3. Closed status vocabulary and the summary line, defined in UI-SPEC before any XAML (G10, E5).
4. Overlap refusal with named paths and one-click guided fix (F1, F4).
5. Restore confirmation copy and result copy naming the safety archive (OD13/OD15).
6. Recovery prompt with defer and open-folder actions (D2, G3).
7. One differentiator: on-demand "Check this backup" (G2). It is the user-visible payoff of persisted hashes
   and is cheap once `ArchiveVerifier` exists.

Defer within v2.0 (first to cut, consistent with §4 cut order): restore preview via `Diff`, second-launch
raise (G5) beyond the notice if the IPC proves fiddly, "Show in folder" links (G8), the migration copy offer
(already first in the cut order; keep the message about where the old archives are).

Never cut: single instance, overlap rule, status vocabulary decision, cancel for hashing and zip.

## Suggested requirement categories

| Category | Contents |
|----------|----------|
| STATUS | closed vocabulary, summary, state filters, session equality memo (G1) |
| BACKUP-UX | skip copy, override, bulk outcome summary, progress and throughput |
| VERIFY | manifest-backed check, failure copy, legacy-archive wording |
| CANCEL | queue-level cancel, intermediate state, close-while-running |
| RESTORE-UX | confirmation copy, result copy, recovery prompt |
| LAYOUT-RULES | overlap explanation and guided fix, add-game inline rejection |
| INSTANCE | notice, raise, catalog name |
| MIGRATION | copy offer, idempotence, already-moved case |

## Sources

- Ludusavi changelog (change-status filter, ask-downgrade, history-file refusal, validation behaviour):
  https://github.com/mtkennerly/ludusavi (CHANGELOG.md, `docs/help/backup-validation.md`,
  `docs/help/selective-scanning.md`, `docs/help/backup-retention.md`, `docs/help/duplicates.md`) - MEDIUM
- Ludusavi issue on redundant backups: https://www.github.com/mtkennerly/ludusavi/issues/341 - MEDIUM
- restic check and verification: https://www.mankier.com/1/restic-check ,
  https://forum.restic.net/t/skip-if-unchanged-usage/8636 - MEDIUM
- Kopia verification: https://kopia.io/docs/advanced/consistency/ - HIGH (official docs)
- Duplicati verification: https://forum.duplicati.com/t/does-duplicati-verify-the-backend-content-at-each-backup/11991 ,
  https://forum.duplicati.com/t/how-to-test-verify-your-backups/3700/5 - LOW-MEDIUM (forum, defaults disputed)
- File History protection status:
  https://learn.microsoft.com/en-us/windows/win32/api/fhcfg/nf-fhcfg-ifhconfigmgr-queryprotectionstatus - HIGH;
  drive-change migration prompt: https://techcommunity.microsoft.com/discussions/windows10space/changing-the-drive-used-by-file-history/1425664 - MEDIUM
- robocopy `/MIR` purge semantics: https://devblogs.microsoft.com/oldnewthing/20161220-00/?p=94975 - HIGH;
  Akeeba self-exclusion: https://www.akeeba.com/documentation/solo/exclude-data-from-backup.html - MEDIUM
- Single-instance pattern: https://learn.microsoft.com/en-us/archive/technet-wiki/34423.create-a-single-instance-desktop-application ,
  https://learn.microsoft.com/windows/apps/windows-app-sdk/applifecycle/applifecycle-single-instance - MEDIUM
- GameSave Manager: no official documentation of restore prompts found; no claims made.
- Copy and interaction conventions (Windows copy dialog, git rebase continue/abort, Word recovery): general
  knowledge, not freshly verified - LOW-MEDIUM
