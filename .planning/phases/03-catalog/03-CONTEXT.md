# Phase 3: Catalog - Context

**Gathered:** 2026-12-10
**Status:** Ready for planning

<domain>
## Phase Boundary

The user's catalog loads, seeds and saves without ever losing a hand edit. A layout where a backup
folder overlaps a save folder is refused before any file is touched. A second copy of the app
cannot run. Requirements CAT-01 to CAT-06, success criteria and process as in `.planning/ROADMAP.md`
"Phase 3: Catalog". This context adds only the two owner decisions below. Everything else follows
the roadmap, OD1, OD14, OD22 and OD25.

</domain>

<decisions>
## Implementation Decisions

### External edit detected on save (CAT-05)
- **D-01:** A write from the UI goes ahead only when the file on disk is byte-identical to what this
  session loaded (or last wrote). If it differs, the write is **refused**: nothing is written, nothing
  is merged, and the UI change is not applied. The result is a failure `OperationResult` with its own
  kind (e.g. `CatalogChangedExternally`), so the App can tell it apart from an I/O error.
- **D-02:** After a refusal the catalog is reloaded from disk, so the session sees the external
  edit, and the user repeats the action. No automatic re-apply onto the fresh file (owner chose
  "refuse and reload" over "reload and re-apply", 2026-12-10: simpler, and it cannot silently merge two
  states).

### Safety copy before the app rewrites the catalog
- **D-03 (amended 2026-12-11, review WR-03):** the safety copy is now made once per adopted on-disk
  version, not once per session — a load that adopts bytes the session has not loaded or written
  resets it, so a hand edit adopted by a D-02 reload gets its own `.bak`. SPEC.md and
  `docs/DECISIONS.md` carry the amendment. Original wording:
- **D-03:** Before the **first write of a session** to an existing catalog, the current file is
  copied byte for byte to a `.bak` beside it: `<catalog file name>.bak` (e.g. `games.json.bak`,
  `retro.json.bak`), in the folder of the resolved catalog path (the path CAT-05 resolves once).
  It replaces an older `.bak`. Later writes in the same session do not touch it, so the `.bak`
  always holds the file as it was before this session changed it, comments included. This always
  happens, not only when entries are damaged.
- **D-04:** If the `.bak` cannot be written, the catalog write is refused, and the catalog stays as
  it was. No write without its safety copy. Seeding an absent catalog (first creation) needs no `.bak`.
- **D-05:** The `.bak` is written through the same temp-file-and-rename path as the catalog itself,
  so a crash cannot leave a half-written safety copy.

### Saving while the catalog has damaged entries
- **D-06:** If the last load reported per-entry problems, **every write from the UI is refused**.
  A rewrite would re-serialise the file and drop the entries that failed to load, which is a lost
  hand edit. The refusal says why and points to opening the games list in the editor. A reload
  that comes back clean lifts the block. The refusal has its own result kind as well.
- **D-07:** A fully malformed catalog stays as CAT-01 says: it is reported, the file is untouched,
  and the session has no games, so no write can arise.

### Claude's Discretion
- Exact result kind names and message wording (English, plain, naming the file and the fix).
- How the session remembers "loaded bytes" (hash or the bytes themselves) and "first write done".
- Whether `.bak` creation is a separate `IFileOperations` call or part of the writer, as long as
  the fault-injection tests can fail it at its own step.

</decisions>

<specifics>
## Specific Ideas

- Test cases to add beside the CAT-05 list: an edit between load and save (refused, reloaded);
  the first write creates the `.bak` with the original bytes; a second write leaves the `.bak` as it is;
  the `.bak` write fails (catalog unchanged); damaged entries block a write; a write after a clean
  reload succeeds; a seeded catalog's first write still creates a `.bak` of the seeded file.

</specifics>

<canonical_refs>
## Canonical References

**Downstream agents MUST read these before planning or implementing.**

### Phase contract
- `.planning/ROADMAP.md` "Phase 3: Catalog": goal, success criteria 1–5, process (Step 0 spike)
- `.planning/REQUIREMENTS.md`: CAT-01 to CAT-06
- `.planning/MILESTONE-CONTEXT.md` §6: OD1 (overlap rule, F1), OD14 and OD25 (single instance, F5), OD22

### Behaviour and design
- `SPEC.md`, catalog sections: comments and trailing commas, and "Comments do not survive a write
  from the app". D-03 now keeps them in the `.bak`, so SPEC.md is revised with the reasoning in v2's
  documentation (Phase 9 at the latest; the planner may do it here).
- `docs/DECISIONS.md`: gets the D-01/D-03/D-06 decision when SPEC.md is revised
- `docs/wiki/index.md`: catalog behaviours (BHV-CATALOG-*)
- `.planning/phases/06-design/06-UI-SPEC.md` §9: the literal copy for the two save refusals
  (D-01/D-02 "changed outside", D-06 "damaged entries") and the reworded "Damaged games list" body.
  The result kinds this phase returns must carry what that copy names: the file, the refused act
  and the damaged lines.

</canonical_refs>

<code_context>
## Existing Code Insights

### Reusable Assets
- `IFileOperations` and its fault-injecting wrapper (Phase 2, CONT-08): the `.bak` copy and the temp-file
  write go through it.
- `IPathCanonicalizer` (Phase 2): resolves the catalog path once and drives the overlap checks.
- `legacy/SavegameBunker/Services/GameCatalog.cs`: v1 load, seed and write logic to copy and adapt as leaf code.

### Integration Points
- The App shows the refusal through `OperationResult`, as the error contract in `CLAUDE.md` describes.

</code_context>

<planning_shape>
## Planning Shape (owner, 2026-12-10)

One plan, run sequentially: Step 0 spike first, then the writer rules D-01 to D-07 together with the
overlap and single-instance work, then the tests listed above and in the roadmap. Do not redo the
research. Do not split it into waves. The decisions are already in this file.

</planning_shape>
