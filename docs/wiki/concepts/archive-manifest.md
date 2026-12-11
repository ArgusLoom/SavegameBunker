---
type: concept
description: "The v2 archive manifest at .savegamebunker/manifest.json: its JSON members, the fail-closed parsing rules, the size cap, why the bytes are deterministic and why there is no archive kind"
last_verified: 2026-12-11
status: stable
applies_to: v2
sources:
  - .planning/MILESTONE-CONTEXT.md
  - .planning/phases/04-backup-and-status/04-RESEARCH.md
---

# Archive manifest

A v2 archive holds, next to the save files, one reserved entry `.savegamebunker/manifest.json`. It describes the
packed bytes, so reuse, verification, status and restore can read an archive without trusting the ZIP's own entry
times (DOS times, two-second resolution) or reopening every file. What a v1 archive holds, and what the reserved
folder means for extraction, is on [Archive layout](archive-layout.md). The tests that hold the rules below are listed
on [Backup engine](../behaviors/backup-engine.md) (BHV-BACKUP-201 to 208).

## Shape

One JSON object, UTF-8 without a byte order mark, no indentation, members in this order, camelCase, case-sensitive:

| Member | Meaning |
|--------|---------|
| `format` | The constant `savegamebunker-manifest`. Anything else is not a manifest. |
| `version` | The integer `1`. A different number is refused, not guessed at. |
| `gameId` | The catalog id of the game the archive belongs to. |
| `saveDirTemplate` | The save-folder template as the catalog spelled it when the archive was written. |
| `createdUtc` | When the archive was written, `"O"` round-trip text ending in `Z`. |
| `complete` | True exactly when `skipped` is empty. |
| `files` | One object per packed file: `path`, `length` (bytes actually packed), `lastWriteUtc` (the source file's time, `"O"` with `Z`) and `sha256` (64 lowercase hex characters of the packed bytes). |
| `emptyDirectories` | Folders without files that a restore has to recreate. |
| `skipped` | Paths that could not be read, each `{ "path", "reason" }` with `reason` one of `accessDenied`, `sharingViolation`, `cloudUnavailable`, `other`. |
| `changedWhileRead` | Files whose content changed while they were read: the archive holds a valid but possibly inconsistent copy of them. |

Paths use the one spelling `ArchiveEntryPath.ZipName` gives: segments joined with `/`, no leading or trailing
separator. The three lists `files`, `emptyDirectories` and `skipped` are sorted by path with an ordinal comparison, so
the bytes do not depend on the order the folder was walked in, and serializing a parsed manifest gives the same bytes.

## Fail closed

An archive can come from another machine or a hand edit, so the manifest is untrusted input (SPEC "Known limits").
The parser refuses, with `ArchiveManifestInvalid` and the reason in the error's diagnostic detail, every one of:

- input over 64 MiB (`Manifest.MaxBytes`), checked before any parsing, and a byte order mark;
- text that is not JSON, a null root, an unknown member, a missing member or a null where a value is required;
- a `format` that differs, or a `version` other than 1;
- a path that `ArchiveEntryPath` refuses (traversal, rooted, reserved device name, trailing dot, invalid character)
  or that is not already in its canonical spelling, so a backslash path is refused and never rewritten;
- two paths equal under `WindowsPathComparer` (ordinal, ignoring case), files and empty directories counted together, so a case pair
  is a duplicate on every host; an NFC/NFD pair is two names and is accepted (BHV-BACKUP-336);
- a hash that is not exactly 64 lowercase hex characters, or a negative length;
- a time that is not UTC text in the one `"O"` spelling (no `Z`, an offset, free text);
- a `complete` flag that contradicts the `skipped` list.

A broken or unsupported v2 manifest is never read as a legacy archive: the presence of the reserved entry means
"v2", and a v2 archive whose manifest does not parse is damaged, not old (C1).

## Why there is no kind

The manifest carries no archive kind and no pre-restore marker (OD15). The file name says what an archive is
(for example the `-partial` suffix, see [Archive naming](archive-naming.md)), and a second statement of it
inside the file could only disagree with the first. A manifest that names such a member is an unknown member and is
refused.

## Changing the format

A new member or a different meaning needs a new `version` and a reader for version 1, because archives written
now stay on the backup volume. The strict reader is what keeps that migration possible: nothing unknown is accepted
today that a later version might mean differently.
