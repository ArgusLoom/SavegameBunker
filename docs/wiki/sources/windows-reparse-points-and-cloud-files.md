---
type: source
description: "Microsoft's placeholder guidance for cloud-file providers and a user report on stat-triggered downloads: what opening a OneDrive placeholder does"
last_verified: 2026-12-08
status: stable
applies_to: both
---

# Windows reparse points and cloud files

- **URLs:**
  - Placeholder guidance for file system drivers: <https://learn.microsoft.com/en-us/windows-hardware/drivers/ifs/placeholders_guidance>
  - A report that `ls` and `stat` on OneDrive trigger downloads: <https://sourceware.org/pipermail/cygwin/2024-March/255623.html>
- **Consulted:** 2026-12-07, in the milestone research on pitfalls. This page was written from those notes and the pages
  were not fetched again.
- **Confidence in the research notes:** medium. The first page is Microsoft documentation read for the attribute names; the
  second is a mailing-list report, not documentation.

## Summary

A OneDrive Files On-Demand file or folder is a reparse point whose content may not be on the disk. The guidance names two
file attributes that mark such an item, `RECALL_ON_DATA_ACCESS` and `RECALL_ON_OPEN`, and warns that an open made only to
read attributes may be treated as a data access. The research read four consequences from it and the report:

- Anything that opens a placeholder for its data, for example to hash it, pack it or call `File.OpenRead`, downloads it.
  Directory enumeration and `File.GetAttributes` do not.
- Opening a handle just to read metadata, as a stat-like check does, can also trigger a download, so a status sweep that
  opens a handle per file could download a user's cloud saves.
- `RECALL_ON_OPEN` appears only in the directory-enumeration attribute classes, so it is not visible on a
  `File.GetAttributes` result, and neither attribute has a named `FileAttributes` member; the raw value has to be tested.
- Walking into a cloud folder fills in its placeholders, which is slow but does not download data.

The Windows Cloud Files API experiment (a sync root registered, placeholder creation failing with `0x8007017C`) is the
project's own run, not an external source; it is described on [Layout generators](../concepts/layout-generators.md).

## What this wiki took from it

- **A placeholder is data, and reading it has a cost.** v1 treats a placeholder as an ordinary file and the operating
  system fetches it on read ([Reparse points](../concepts/reparse-points.md)). The sources explain why that is cheap to
  say and not free to do.
- **A rule for v2's status, recorded in the milestone context and consistent with the above.** The provisional status
  comparison reads metadata only and never hydrates a cloud file; only a decision that skips writing needs a content hash.
- **No test can build a placeholder here (UD-2).** The documentation describes how a provider creates one; the research
  could not reproduce it, so the cloud-placeholder capability probe always reports `platform:`.

## Pages that rely on it

- [Reparse points](../concepts/reparse-points.md): how a placeholder differs from a link.
