# Phase 9: Cutover - Context

**Gathered:** 2026-12-28
**Status:** Ready for planning
**Source:** owner, in conversation at the start of `/gsd-plan-phase 9` (no discuss-phase run: the ROADMAP fixes scope and success criteria, only the points below were open)

<domain>
## Phase Boundary

v2.0.0 is released with documentation that describes v2, a deterministic release build and a v1 fallback
note, and `dev/refactoring` is merged to `main` (REL-01 to REL-04). Scope and success criteria are in
ROADMAP Phase 9 and MILESTONE-CONTEXT §5.
</domain>

<decisions>
## Implementation Decisions

- **D-01:** No tag on the old tip of `dev/refactoring`
  - The branch tip gets no archive tag before the merge (owner, 2026-12-28).
  - Consequence to plan for: `docs/wiki/`, `tests/SavegameBunker.Acceptance/Fixtures/README.md` and the
    planning files cite hashes that exist only on this branch. Nothing may rely on a tag to resolve them.

- **D-02:** No squash and no merge before the owner's OK; not everything in one commit
  - The plan stops at a blocking owner checkpoint before any squash, history rewrite or merge to `main`.
  - The history must not land in `main` as one single commit. The owner's preference is one commit per phase.
  - The exact split is decided together with the owner at that checkpoint, not in the plan. The plan prepares
    the options and their trade-offs (phases overlap in time) and performs none of them beforehand.

- **D-03:** OneDrive is a named limit, not a release blocker
  - v2.0.0 ships without the checks against a real OneDrive client (04-UAT test 3, 07-UAT cases 7 and 9). The
    owner's PC has no OneDrive client.
  - SPEC.md and README say that save folders with online-only OneDrive files were not checked with a real
    client.

- **D-04:** v2 restores a v1 backup that carries a stale v2 manifest, after a confirmation (owner, 2026-12-28, after research)
  - Case, reproduced in research: v1.0.2 restores a v2 archive and extracts `.savegamebunker/` into the save
    folder, the saves change, v1 backs the folder up. Today v2 refuses to restore that archive, because the
    stale manifest does not match the files.
  - Decision: change the code. v2 recognises such an archive and restores it after the user confirmed a
    question that says what is different about it.
  - Bounds: this relaxes the rule that a broken manifest always means a refusal, so it stays as narrow as
    possible. Everything that cannot be told to be such a v1 backup is still refused. Such an archive never
    counts as verified against its manifest, is never reused as a safety copy, and the extracted
    `.savegamebunker/` stays out of the live save folder. The restore order (ask, `EnsureBackup`, stage, swap)
    does not change. New tests cover the accepted case and the refused neighbours.
  - SPEC.md, docs/DECISIONS.md and the wiki behaviour entry change in the same plan as the code.

- **D-05:** The 39 "planner default, owner to confirm" rows in docs/DECISIONS.md are confirmed
  - The owner confirms them as a block (2026-12-28). The marker is removed and the decisions stay as written;
    a row that D-04 changes is updated.

- **D-06:** License file: all package notices plus links to the Microsoft licenses
  - The download carries the unchanged license and notice files of every package inside the exe (WPF-UI,
    WPF-UI.Abstractions, CommunityToolkit.Mvvm, both .NET runtime packs), the notices of `dotnet/wpf`, and a
    header that names and links the .NET Library License and the Windows SDK license.
  - The exe stays self-contained. Whether links are legally enough was not settled by research; the owner
    chose this form knowing that.

### D-07 to D-11: research questions decided by Claude on the recommendation; the owner may revise them at the checkpoint
- **D-07:** Reproducibility claim. The wording stays "rebuild on the same CI image" (REL-02) and covers the
  exe only. The release notes record the SDK version and the runner image. No exact SDK pin. The texts add "with the
  same SDK version", because the image alone is not enough (09-REVIEWS.md).
- **D-08:** Branch-only hashes. The hashes in wiki `sources:` and prose and in the fixtures README are
  replaced by an accepted form that needs no branch commit, before the checkpoint of D-02. Whether
  `origin/dev/refactoring` is kept is asked at that checkpoint.
- **D-09:** No `games.json` in the v2 download. Unzipping v2 over a v1 folder must never overwrite a catalog.
  The app seeds the template when none exists.
- **D-10:** Reference machine. SPEC records the measured figures with a generic hardware description that the
  owner confirms at the checkpoint; no computer or user name.
- **D-11:** MILESTONE-CONTEXT §5 case (1). One acceptance test drives restore over a matching manifest with a
  corrupt payload. It is a product test, not a guard, so the tooling freeze does not apply.

### Carried forward (decided earlier, not reopened)
- `legacy/`, `V1Driver` and `Acceptance.V1` are deleted with every dependent as the cutover's last code
  commit (owner, 2026-12-12; ROADMAP Phase 9 criterion 4).
- The download carries the license notices named in ROADMAP Phase 9 criterion 5 (owner, 2026-12-28).
- Pushes to `main`, force pushes and tags are never made without the owner. The tag `v2.0.0` triggers
  `release.yml`, so it is an owner step as well.
- No new guard, lint or gate (tooling freeze, ROADMAP). Existing tooling is kept working.

### Claude's Discretion
- Plan split, wording of the documentation, and how the release workflow packs help and notices.
</decisions>

<canonical_refs>
## Canonical References

- `.planning/ROADMAP.md` Phase 9: scope, success criteria, process notes, tooling freeze
- `.planning/MILESTONE-CONTEXT.md` §5: milestone success criteria and known limits
- `.planning/REQUIREMENTS.md`: REL-01 to REL-04
- `.planning/STATE.md`: entries that name Phase 9 (help folder of the v2 build, README wording)
- `.github/workflows/release.yml`, `test.yml`, `pages.yml`: still point at `legacy/`
</canonical_refs>

<deferred>
## Deferred Ideas

- Real OneDrive check (see D-03), when a machine with a client is available.
</deferred>
