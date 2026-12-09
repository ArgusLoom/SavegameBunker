---
type: source
description: "Open Knowledge Format, the part this wiki adopts: the type, description and status frontmatter fields, pinned to the v0.3 naming"
last_verified: 2026-12-08
status: stable
applies_to: both
---

# Open Knowledge Format (frontmatter fields)

- **URL:** none recorded. Neither the wiki schema notes nor the phase research name a location for the specification,
  and this page does not guess one. Add the address here when the owner supplies it.
- **Version pinned:** v0.3 naming. The specification was pre-1.0 when the schema was agreed, so the wiki adopts it only
  in part.
- **Consulted:** 2026-12-07, when the owner agreed the wiki schema (decision OD9). This page was written from the notes of
  that decision, not from the specification text.

## Summary

The Open Knowledge Format describes pages of knowledge as files that start with a block of metadata. The part the project
uses is small: a required `type` that says what kind of page it is, a required `description` of one line that says what
the page answers, and a lifecycle field `status`. Keys it does not define are allowed, so a project can add its own.

## What this wiki took from it

- **`type` and `description`** as required fields on every page except `log.md`. The `description` is what an LLM reads
  to decide whether to open a page, so each says what question the page answers.
- **`status`** with the values `draft`, `stable` and `deprecated`, defaulting to `stable`. A `deprecated` page needs a
  `superseded_by` link.
- **Unknown extra keys are allowed.** That is what lets the wiki add `last_verified`, `applies_to`, `sources` and
  `verified_by` without leaving the format.
- **No full adoption.** The page types, the lint rules and the `applies_to` field are the project's own, so a change in the
  specification does not break the lint.

## Pages that rely on it

- [About this wiki](../about.md): the frontmatter rules and the adaptations from the format.
- Every page in the wiki, through its frontmatter block, which `scripts/lint-wiki.ps1` checks.
