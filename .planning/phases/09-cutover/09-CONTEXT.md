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

### D-01 No tag on the old tip of `dev/refactoring`
- The branch tip gets no archive tag before the merge (owner, 2026-12-28).
- Consequence to plan for: `docs/wiki/`, `tests/SavegameBunker.Acceptance/Fixtures/README.md` and the
  planning files cite hashes that exist only on this branch. Nothing may rely on a tag to resolve them.

### D-02 No squash and no merge before the owner's OK; not everything in one commit
- The plan stops at a blocking owner checkpoint before any squash, history rewrite or merge to `main`.
- The history must not land in `main` as one single commit. The owner's preference is one commit per phase.
- The exact split is decided together with the owner at that checkpoint, not in the plan. The plan prepares
  the options and their trade-offs (phases overlap in time) and performs none of them beforehand.

### D-03 OneDrive is a named limit, not a release blocker
- v2.0.0 ships without the checks against a real OneDrive client (04-UAT test 3, 07-UAT cases 7 and 9). The
  owner's PC has no OneDrive client.
- SPEC.md and README say that save folders with online-only OneDrive files were not checked with a real
  client.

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
