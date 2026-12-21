# Phase 8: Remaining UI - Context

**Gathered:** 2026-12-21
**Status:** Ready for planning
**Source:** owner, in conversation (no discuss-phase run: APP-13 says "as in v1", and `06-UI-SPEC.md` §9 and §12 settle texts and behaviour)

<domain>
## Phase Boundary

Every remaining v1 dialog and shortcut works again in the v2 UI (APP-13, APP-14): Add game, Find games,
restore picker with delete, change save folder, About, theme, Ctrl+B/Ctrl+R with a focused search box and
after filtering, 125-150 % text scaling. Scope and success criteria are in ROADMAP Phase 8.
</domain>

<decisions>
## Implementation Decisions

### D-01 Theme choice stays session-only, as in v1
- The theme switch changes the theme for the running session only. It is not written to `settings.json`.
- Why: APP-13 says "as in v1", and OD23 limits `settings.json` to window state, the last catalog and
  `logLevel`. A saved theme choice stays a wishlist item (`.planning/WISHLIST.md`, light theme limitation).

### D-02 The restore picker refuses to delete an archive while the game has an open restore journal
- While an unfinished restore journal exists for a game, the delete button of its restore picker refuses
  and says why; nothing is deleted.
- Why: the safety archive of an interrupted restore is what recovery at the next start uses (Phase 5,
  `RestoreRecoveryTable`). `ArchiveStore.DeleteAsync` deletes exactly one file and does not check journals,
  so the rule belongs to the delete flow. Simplest safe form: the refusal covers every archive of that game,
  not only the one the journal names.

### D-03 to D-06: research open questions, decided by Claude on the recommendation (owner 2026-12-21: "follow your recommendations"); the owner may revise them at acceptance
- **D-03 Add game and a missing save folder:** the same rule as Change save folder (BHV-UI-203/204): a folder
  that does not exist is refused, except when it comes from a known-game suggestion, where the game may not
  have written its first save yet.
- **D-04 Stale selection:** Ctrl+B and Ctrl+R act only on a visible, focused game. A game the filter hides is
  never the target, even when it was selected or ticked before.
- **D-05 Deleting a backup is a queue operation:** a new `OperationKind.Delete` in Core, so the delete is
  gated, cancellable before it starts and shown like every other operation (no flow-owned busy flag).
- **D-06 Find games, games already in the list:** a count only ("‹n› already in your list"), plus the names of
  left-out shared games.
- UIA-047 (the diagnostic hook) stays an open owner question from Phase 7.

### Claude's Discretion
- Everything else follows v1 behaviour and `06-UI-SPEC.md`. New flows are their own classes in
  `App/ViewModels/` and do not widen `ShellStartup` or `ShellActions` (interim review, 2026-12-21).
</decisions>

<deferred>
## Deferred Ideas

- Saved theme choice (D-01).
- High Contrast, screen-reader support and Alt access keys (ROADMAP Phase 8 process).
</deferred>

---

*Phase: 08-remaining-ui*
*Context gathered: 2026-12-21*
