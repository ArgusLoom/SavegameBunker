---
type: case
description: "Backup names were formatted in the user's calendar but read back as Gregorian, so a Thai, Persian or Arabic regional format made every game read up to date"
last_verified: 2026-12-08
status: stable
applies_to: v1
sources:
  - bfb2920
  - src/SavegameBunker/Services/BackupService.cs#L196-L201@v1.0.2
  - tests/SavegameBunker.Tests/BackupServiceTests.cs#L95-L121@v1.0.2
  - CHANGELOG.md#L62-L66@v1.0.2
  - .planning/ROADMAP.md@v1.0.2
---

# The archive name was written in the user's calendar

- **Status:** fixed in v1 (listed under release 1.0.2 in the changelog)
- **Severity:** high for the affected users: the app told them their saves were safe when they were not
- **Found:** 2026-11-18, in the audit scan of the released app (`.planning/ROADMAP.md@v1.0.2` lists "archive timestamp culture" among the quick fixes of that scan)
- **Fixed in:** `bfb2920`
- **Area:** backup naming, status verdict

## Symptom

On a Windows regional format whose default calendar is not Gregorian (Thai, Persian, Arabic), a new backup was named
with that calendar's year, for example 2569 for 2026. The game then read "up to date" even after its saves changed,
and "Back up all changed" skipped it (`CHANGELOG.md#L62-L66@v1.0.2`).

## Root cause

The name was formatted with the current culture and read back with `InvariantCulture`. The newest archive therefore
parsed as a time centuries in the future. The comparison "is the backup newer than the last save change" was then true
for every later change, so the verdict never moved off "up to date" (`bfb2920` commit message).

## How it was found

By the audit scan, not by a user report. No report or reproduction on a real Thai-format machine is recorded; the
commit states the mechanism and adds a regression test for several cultures.

## Reproduction

Run a backup with the thread culture set to `th-TH`, `fa-IR` or `ar-SA` and list the archive: the file name year is not
the Gregorian year. v1's test does this through a theory over cultures
(`tests/SavegameBunker.Tests/BackupServiceTests.cs#L95-L121@v1.0.2`).

## Fix

The timestamp is formatted with `CultureInfo.InvariantCulture` when the name is built
(`src/SavegameBunker/Services/BackupService.cs#L196-L201@v1.0.2`). Archives written before the fix keep their names, so
a Thai-format user may still hold archives dated in the wrong year.

## Regression guard

BHV-BACKUP-002 in [Backup archive](../behaviors/backup-archive.md), a contract test that runs the backup under several
cultures.

## How to spot this class of problem

Any text that is written by one code path and parsed by another must use the same culture on both sides, and a
persisted name or file must never use the culture of the machine. A formatted date that is later compared as a date is
the signal.

## Related

- [Same-second archive names](../pitfalls/same-second-archive-names.md)
- [Archive naming](../concepts/archive-naming.md)
- [Wall-clock comparison](../concepts/wall-clock-comparison.md)
- [Status comparison](../behaviors/status-comparison.md)
