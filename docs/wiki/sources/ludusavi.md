---
type: source
description: "Ludusavi, an open-source game save backup tool, as peer precedent for skip-if-unchanged, change status, validation and restore guards"
last_verified: 2026-12-08
status: stable
applies_to: both
---

# Ludusavi

- **URLs:**
  - Project, with its changelog and help pages on backup validation, selective scanning, retention and duplicates:
    <https://github.com/mtkennerly/ludusavi>
  - Issue about redundant backups: <https://github.com/mtkennerly/ludusavi/issues/341>
- **Consulted:** 2026-12-07, in the milestone research on features. This page was written from those notes and the pages
  were not fetched again.
- **Confidence in the research notes:** medium (documentation and changelog, no run of the tool).

## Summary

Ludusavi is a tool that backs up and restores save data for many PC games. As the research read it, it creates a new backup
only when the saves changed and gives each scan result a change status (new, updated, unchanged, unscanned) that can be
filtered. It offers a preview before a backup, keeps a history file per game, and refuses to back up a game whose history
file cannot be read instead of deleting old backups. Its "validate" action checks that the history file parses and that the
files it names exist; it does not check content hashes. A flag asks before restoring an older backup over a newer state.

## What this wiki took from it

- **Peer precedent for skip-if-unchanged with an override.** A backup that creates nothing when nothing changed is not an
  invention of this project, and the research cites Ludusavi as offering force-style overrides. It is background for decision OD8 and
  BHV-BACKUP-034 in [Backup archive](../behaviors/backup-archive.md); the decision itself does not depend on it.
- **A reason to verify by content.** The research found no peer in the game-save space that persists per-file hashes and
  checks them later; Ludusavi checks names. That is part of the research's case for the hashes the v2 manifest persists.
- **The vocabulary of a change status.** A verdict per game that the user can filter on is familiar from this tool; the
  status verdicts of this project are its own and are held in [Status comparison](../behaviors/status-comparison.md).
- **The downgrade guard.** Showing the direction of a restore is precedent for the restore confirmation.

## Pages that rely on it

No page cites this one as a source for a claim about v1. It is registered because the research used it as precedent and the
wiki's rule is that every external reference has a page here. [Backup archive](../behaviors/backup-archive.md) is the page the
skip-if-unchanged precedent is closest to.
