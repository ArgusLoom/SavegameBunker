---
type: pitfall
description: "Which Windows path spellings resolve to one final path, which fail closed, how long a dead share blocks, and why the overlap rule compares canonical paths"
last_verified: 2026-12-10
status: stable
applies_to: v2
sources:
  - .planning/spikes/02-catalog-paths-and-mutex/README.md
  - .planning/MILESTONE-CONTEXT.md
verified_by:
  - BHV-LAYOUT-004
  - BHV-LAYOUT-009
  - BHV-LAYOUT-015
  - BHV-LAYOUT-016
  - BHV-LAYOUT-017
  - BHV-LAYOUT-018
  - BHV-LAYOUT-020
---

# Final paths on Windows

## Trap

Two wrong assumptions behind the overlap rule ([Overlapping backup and save folders](overlapping-backup-and-save-folders.md)):

- Two paths name different folders when their strings differ.
- Resolving a path is a quick local call that cannot hang.

Neither holds on Windows.

## Symptom

Measured on NTFS with the shipped v2 `WindowsPathCanonicalizer` (spike 02, not elevated):

| Spelling | Result |
|----------|--------|
| Junction (`mklink /J`), also with a nonexistent leaf below it | Resolves to the target; the raw string compare says "not inside", the canonical compare says "inside" |
| `subst` drive (root, inner folder, nonexistent folder) | Resolves to the mapped folder |
| Volume GUID path `\\?\Volume{...}\...` and the `\\?\C:\...` form | Resolves to the plain DOS path |
| Trailing separator, `..` segments, a nonexistent subfolder | Resolves to the plain path; the raw compare was already right |
| 8.3 short name | Resolves to the long name where 8.3 names exist; not testable on a volume with them disabled |
| `\\localhost\C$`, `\\127.0.0.1\C$`, `\\<machine>\C$`, `\\[::1]\C$` | Returns `null` (fail closed) when the admin share does not exist. Where it exists, Windows hands back a UNC final path that is not `X:\...`, so the canonicalizer maps a loopback admin share to its drive letter |
| A dead share `\\192.0.2.1\share\x` | Returns `null`, but the first call blocked for **21 s**; the next calls failed at once because Windows caches the failure |

## Why it happens

- A path is only a name. A junction, a `subst` drive, a volume GUID and a short name are all other names for a
  folder that has one real location, and only the file system knows it. `GetFinalPathNameByHandleW` reports that
  location; `LinkTarget` alone misses `subst`, short names and on-disk case.
- A network name has no local answer. Opening a path on a share that does not respond waits for the SMB
  connection attempt to fail, which takes tens of seconds, and it does that on whichever thread asked.
- Admin shares (`C$`) are a machine setting (`AutoShareWks`); a machine without them cannot show the loopback
  spelling at all.

## What works

- Compare **resolved** paths, never the typed ones: the backup root, every archive folder `<root>/<id>` and every
  save folder go through the canonicalizer first, then `WindowsPathComparer.IsSameOrInside` decides.
- Treat `null` as "Unknown", never as "no overlap": an action refuses on it, the load only reports it.
- Resolve off the calling thread behind a time limit (3 s). A call that outlives the limit marks its volume slow
  until it returns, and every other call on that volume answers Unknown at once, so a dead share costs one limit
  per check, not one per path.
- A path that does not exist yet resolves its nearest existing ancestor and appends the rest, so a backup root that
  is about to be created is still checked.

- A `\\?\` or `\\.\` path is not normalised by `Path.GetFullPath`, so one with a `.` or `..` segment is Unknown
  instead of being walked lexically.

## Accepted limit

Loopback detection knows `localhost`, the loopback addresses and this machine's NetBIOS name. A share on this
machine spelled with its DNS name or a LAN address is not recognised as loopback: if Windows reports such a UNC
final path, it never compares equal to the same folder's drive path and the verdict can be Disjoint for a real
overlap. Closing it means resolving the host name against the local interfaces, which would add network access
(DNS) to a save path check that is otherwise local, so the owner accepted the limit (review IN-04, 2026-12-11). The
same-machine admin-share spelling is mapped, and any other UNC form on a loopback server is Unknown.

## Rebuild checklist

- [ ] Every overlap comparison runs on canonical paths from `IPathCanonicalizer`.
- [ ] No resolve runs on the UI thread without the time limit.
- [ ] A `null` canonical path is Unknown and the pre-action check refuses on it.
- [ ] Loopback admin-share spellings are mapped to the drive letter, and any other UNC path on a loopback server is
      Unknown.

## Distilled from

- Spike 02, `.planning/spikes/02-catalog-paths-and-mutex/README.md`, with the raw output beside it.
- `.planning/MILESTONE-CONTEXT.md` F1 (the overlap rule), OD1, OD14, OD22 and OD25.
