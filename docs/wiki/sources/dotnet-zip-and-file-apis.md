---
type: source
description: "Microsoft Learn pages on ZIP handling in .NET: the best-practices guidance, the ZipArchive constructor and the entry last-write-time limits"
last_verified: 2026-12-08
status: stable
applies_to: both
---

# .NET ZIP and file APIs

- **URLs:**
  - Best practices for ZIP and TAR archives: <https://learn.microsoft.com/en-us/dotnet/standard/io/zip-tar-best-practices>
  - `ZipArchive` constructors: <https://learn.microsoft.com/en-us/dotnet/api/system.io.compression.ziparchive.-ctor>
  - `ZipArchiveEntry.LastWriteTime`: <https://learn.microsoft.com/en-us/dotnet/api/system.io.compression.ziparchiveentry.lastwritetime>
- **Consulted:** 2026-12-07, in the milestone research on pitfalls. This page was written from those notes and the pages
  were not fetched again, so a claim here is the research's reading of the documentation, with the confidence the research
  gave it.
- **Confidence in the research notes:** high for the last-write-time limits, the CRC statement and the size enforcement;
  low to medium for the entry-name encoding, where the constructor page and the best-practices page were read as
  disagreeing.

## Summary

The three pages describe what the ZIP classes in `System.IO.Compression` promise and where they stop. The best-practices
page covers extraction: on Windows `ExtractToDirectory` rewrites control characters and some reserved characters in entry
names, its check that an entry stays inside the destination is documented as best effort, the runtime does not let an
entry's stream yield more bytes than the length it declares, opening an archive in update mode loads its entries into
memory, and the CRC-32 of an entry is not validated on read in .NET 10 (the research notes say validation arrives in
.NET 11). The constructor page covers how entry names are decoded and encoded. The last-write-time page says an entry's
time has two-second resolution, no zone, and a valid range of 1980 to 2107, and that setting a time outside the range
throws.

## What this wiki took from it

- **The entry-time limits.** The range and the two-second resolution explain why v1 clamps an entry's time and why the
  acceptance suite compares entry times with a two-second tolerance ([Archive layout](../concepts/archive-layout.md),
  [Wall-clock comparison](../concepts/wall-clock-comparison.md)).
- **Why v1 hashes instead of trusting the ZIP.** With no CRC validation on read, a structurally valid archive can still
  hold a flipped bit, so v1 hashes every entry against the file on both backup and restore. The reasoning is in v1's own
  comments; the documentation is the reason it holds for .NET 10.
- **For the rebuild, not yet on another page.** The extraction name rewriting and the best-effort containment are
  reasons a v2 membership check against the manifest must compare the names as they land on disk and not only as they
  are written in the archive, and an explicit UTF-8 encoding for names is advised. Both are open points in the research,
  not settled behaviour.

## Pages that rely on it

- [Archive layout](../concepts/archive-layout.md): the entry-time limits and how an archive is verified.
- [Wall-clock comparison](../concepts/wall-clock-comparison.md): the entry-time resolution and the zone-less time.
