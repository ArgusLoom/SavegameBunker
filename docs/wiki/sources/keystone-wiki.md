---
type: source
description: "The Keystone project's docs/wiki and lint script, the working wiki this one is adapted from, and what was kept and changed"
last_verified: 2026-12-08
status: stable
applies_to: both
---

# Keystone's `docs/wiki/`

- **URL:** none. Keystone is a sibling project of the owner, read from a local checkout; no public address is recorded.
  The parts used are its `docs/wiki/` folder, its `scripts/lint-wiki.ps1` and its `.github/workflows/wiki-lint.yml`.
- **Consulted:** 2026-12-07 for the schema (decision OD9) and 2026-12-08 for the phase research, which read the lint
  script (about 90 lines) and its workflow. This page was written from those notes.
- **Kind of source:** a project in daily use, so a proven starting point rather than documentation.

## Summary

Keystone keeps a wiki next to its code. It orders its sources of truth (code and tests, then the specification, then the
decision record, then the wiki, which is never authoritative), gives every page a frontmatter block with a `last_verified`
date, writes each non-trivial defect up on a case page from a fixed template, links pages with relative links only, keeps
a newest-first log, and checks all of it with a lint script that CI runs on every change under the wiki folder.

## What this wiki took from it

- **The source-of-truth hierarchy.** When the wiki contradicts code, specification or decisions, the wiki is wrong.
- **The frontmatter set** (`type`, `description`, `last_verified`) and the 180-day staleness warning.
- **The case template** for a defect with user-visible impact or a long diagnosis, unchanged.
- **Relative links only, a newest-first log, and "do not invent details"**, with documentation proportional to the change.
- **The lint script as the base**, copied and extended: `scripts/lint-wiki.ps1` adds broken-relative-link checks,
  behaviour-ID checks in both directions, the v1-test coverage check against the tag and the citation check. Keystone's
  script does not check relative links, and the rest belongs to features Keystone's wiki does not have. It runs in CI on
  `ubuntu-latest`.

What differs, and why: Keystone has no `invariants/` or `behaviors/` folders. Here the old tests are deleted after they are
ported, so the wiki is the map from each behaviour ID to the test that holds it. That is described in
[About this wiki](../about.md).

## Pages that rely on it

- [About this wiki](../about.md): the origin and the adaptations.
