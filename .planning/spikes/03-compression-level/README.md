# Spike 03: compression level of the backup writer

**Date:** 2026-12-11, Phase 4, plan 04-05.
**Question:** Assumption A2 of the phase: does `CompressionLevel.Fastest` beat `Optimal` by enough to
change the writer's default? The rule the owner set: `Optimal` stays unless `Fastest` is at least about
twice as fast **for** under about 15 % larger archives on the measured sets.
**Run:** `dotnet run -c Release -- --synthetic` in this folder (Windows 11, NTFS, .NET 10, 8 logical
processors). Raw output: `spike-output.txt`. The program packs each set with `ZipArchive` at both levels
into a temp file, then reads every entry back to the end (what the verifier does). Each figure is the median
of three runs after one warm-up. It prints set labels and figures, never a path. It is not in the solution or
in CI, uses in-box APIs only and imports none of the repository props.

**Data.** No real game saves were measured. The dev host has no Saved Games or `My Games` content to use, and
the spike does not look through personal folders. The three sets are generated with a fixed seed and shaped
like real saves: **set A** is 3,000 small JSON-like text files in 30 folders, **set B** is 40 files of
smooth float arrays and structured integers (serialized game state), **set C** is 30 random 1.5 MB blobs
(already compressed or sealed content, such as screenshots) plus 5 small text files. The owner should re-run
the spike on real saves: `dotnet run -c Release -- "<save folder>" "<another folder>"`.

## Results

| Set | Files | Source MB | Level | Archive MB | Ratio | Pack ms | Verify ms |
|-----|-------|-----------|-------|------------|-------|---------|-----------|
| A (many small text files) | 3000 | 11.1 | Optimal | 2.6 | 0.23 | 338 | 42 |
| A (many small text files) | 3000 | 11.1 | Fastest | 3.8 | 0.34 | 230 | 29 |
| B (structured binary) | 40 | 40.0 | Optimal | 27.2 | 0.68 | 899 | 112 |
| B (structured binary) | 40 | 40.0 | Fastest | 32.1 | 0.80 | 344 | 109 |
| C (mostly incompressible) | 35 | 45.0 | Optimal | 45.0 | 1.00 | 1146 | 17 |
| C (mostly incompressible) | 35 | 45.0 | Fastest | 47.5 | 1.05 | 548 | 130 |

| Set | Fastest packs | Archive size with Fastest | Meets the A2 rule |
|-----|---------------|---------------------------|-------------------|
| A | 1.47x as fast | 45.9 % larger | no (not twice as fast, far over 15 %) |
| B | 2.61x as fast | 18.0 % larger | no (over 15 %) |
| C | 2.09x as fast | 5.4 % larger | yes, but only because the data cannot be compressed |

## Verdict

**Optimal stays.** Fastest meets the rule on one set only, the one whose content does not compress, where the
saving is a second on 45 MB. On the two sets with compressible content, which is what most saves are, it
either is not twice as fast (A) or makes the archive 18 % larger (B). Optimal's cost in absolute terms is
small: about a second for 45 MB, and a typical save folder is far smaller. No change is made to the seam. Had
the verdict been Fastest, it would be one `ArchivePayload` field and its own plan, never a seam constant. The
measurement is synthetic, so the owner may re-run it on real saves before the decision is final. A result that
meets the rule on real data would reopen A2.
