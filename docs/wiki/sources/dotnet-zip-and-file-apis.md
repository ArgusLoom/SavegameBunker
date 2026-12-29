---
type: source
description: "Microsoft Learn pages on ZIP handling in .NET: the best-practices guidance, the ZipArchive constructor and the entry last-write-time limits"
last_verified: 2026-12-29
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
- **Observed in v2 (plan 04-05): entry-name encoding.** The seam passes an explicit UTF-8 encoding without a byte order
  mark when it creates an archive and when it extracts one, and the verifier and the archive store read with the same
  encoding. Reading the raw local file headers of a written archive, general-purpose bit 11 (the UTF-8 flag) is set on
  every entry, the ASCII manifest entry included, with an explicit UTF-8 encoding. A name with a BMP character beyond ASCII and
  one with a surrogate pair round trip. A verifier test clears the flag and still matches the names, so the result does
  not depend on the machine's code page ([Backup engine](../behaviors/backup-engine.md), BHV-BACKUP-264 and 273).
- **Observed in v2 (plan 04-05): Zip64.** `ZipArchive` wrote a Zip64 end-of-central-directory record on its own for a
  tree of 65,536 files, and the archive verified (BHV-BACKUP-277).
- **Observed in v2 (plan 04-05): compression level.** Measured on 2026-12-11 on three generated sets shaped like
  saves, so these are synthetic figures and no real save folder was measured:

  | Set | `Optimal` | `Fastest` |
  |-----|-----------|-----------|
  | 3,000 small text files, 11.1 MB | 2.6 MB in 338 ms | 3.8 MB in 230 ms (1.47x as fast, 45.9 % larger) |
  | 40 structured binary files, 40 MB | 27.2 MB in 899 ms | 32.1 MB in 344 ms (2.61x, 18.0 % larger) |
  | 35 files that do not compress, 45 MB | 45.0 MB in 1,146 ms | 47.5 MB in 548 ms (2.09x, 5.4 % larger) |

  The owner's rule was: take `Fastest` if it is at least about twice as fast for under about 15 % larger. Only the
  set that does not compress meets it, so `Optimal` stays.
- **Measured (milestone research, 2026-12-07; Windows in Central European time and Linux in UTC).** An entry time is
  a DOS time and is floored to an even second, and .NET writes no extra field with a finer time. The round trip
  depends on the machine's zone: the setter keeps the wall-clock digits and the getter attaches the local offset, so
  a test that asserts an entry time behaves differently on the two runners. The setter throws for a time before 1980
  or after 2107. `ZipArchive.CreateEntry` reads the wall clock for the default time, so a writer sets
  `LastWriteTime` itself. A name with characters beyond ASCII sets the UTF-8 flag by itself. `ZipArchive` accepts
  `Save.dat` beside `save.dat`, two entries with one name, and both the composed and the decomposed spelling of a
  name, so the unique-destination check is the reader's own.
- **For the rebuild, not yet on another page.** The extraction name rewriting and the best-effort containment are
  reasons a v2 membership check against the manifest must compare the names as they land on disk and not only as they
  are written in the archive. That is an open point in the research, not settled behaviour; the explicit UTF-8 encoding
  it advised is now in place (above).

## Pages that rely on it

- [Archive layout](../concepts/archive-layout.md): the entry-time limits and how an archive is verified.
- [Wall-clock comparison](../concepts/wall-clock-comparison.md): the entry-time resolution and the zone-less time.
