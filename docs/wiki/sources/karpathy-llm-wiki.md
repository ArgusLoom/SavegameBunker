---
type: source
description: "Karpathy's LLM-wiki pattern: the three layers, the three operations and the index and log files this wiki is built on"
last_verified: 2026-12-08
status: stable
applies_to: both
---

# Karpathy's LLM-wiki pattern

- **URL:** <https://gist.github.com/karpathy/442a6bf555914893e9891c11519de94f>
- **Consulted:** 2026-12-07, when the owner agreed the wiki schema (decision OD9). This page was written from the
  schema notes of that decision and did not fetch the gist again, so it summarises the pattern as the project read it
  and does not quote it.
- **Kind of source:** an author's write-up of a working pattern, not a specification.

## Summary

The pattern describes a knowledge base kept up by an LLM, in three layers: raw sources, the wiki the LLM writes, and a
schema that tells the LLM how to do it. Three operations work on it: ingest, query and lint. Two files give it shape: an
index that maps every page and is read first, and a chronicle that records what was done and when. Ingest is done one
source area at a time and supervised, not left to run unattended.

## What this wiki took from it

- **The three layers, with the raw layer already fixed.** There is no `raw/` folder: the frozen tag `v1.0.2` and the
  repository documents are the raw layer, cited by path and tag, and the tag must never move.
- **The schema layer as a document the LLM follows.** The rules live in the "The Wiki" section of `CLAUDE.md` and in
  [About this wiki](../about.md).
- **Ingest, query and lint as the three operations**, each logged. The project gives lint two forms: the script on every
  change and a periodic semantic pass by the LLM.
- **`index.md` as the map and `log.md` as the chronicle**, newest entry first. A question is answered from the index first,
  then the pages, then the cited source lines.
- **Supervised ingest, one source area per session.** The phase-1 ingest order follows it, with parallel agents returning
  their index and log lines to a merger instead of writing the shared files themselves.

## Pages that rely on it

- [About this wiki](../about.md): the origin, the layers and the operations.
