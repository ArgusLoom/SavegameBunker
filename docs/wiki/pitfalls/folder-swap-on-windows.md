---
type: pitfall
description: "Which error Windows returns when a save folder cannot be moved aside or deleted, and why a failed delete is not all-or-nothing"
last_verified: 2026-12-16
status: stable
applies_to: both
sources:
  - f9d07f6
  - .planning/spikes/01-restore-swap/README.md
  - .planning/research/PITFALLS.md
verified_by:
  - BHV-RESTORE-019
  - BHV-RESTORE-023
  - BHV-RESTORE-048
  - BHV-RESTORE-060
---

# Folder swap on Windows

## Trap

Two wrong assumptions about the swap ([Restore ordering](../invariants/restore-ordering.md)):

- The kind of failure can be read from the exception type.
- A tree delete either succeeds or leaves the tree as it was.

Neither holds on NTFS.

## Symptom

Both were measured on NTFS with the v2 `PhysicalFileOperations`, not elevated (spike `f9d07f6`):

| Situation while the live folder is moved aside | What Windows returns |
|------------------------------------------------|----------------------|
| A file inside is open, with **any** share mode, including `ReadWrite \| Delete` | `IOException` with HResult `0x80070005` (ACCESS_DENIED), at once |
| A file inside is memory-mapped | `0x80070005`, at once |
| An antivirus-style lock that is released 300 ms later | `0x80070005`, at once: a retry keyed on sharing violations never fires |
| A process has its working directory inside the folder (a terminal) | `0x80070020` (SHARING_VIOLATION) |
| A `FileSystemWatcher` watches the folder (sync clients, launchers) | No error: the move succeeds |
| The game recreated the live folder before the move in | Move in fails with `0x800700B7` (ALREADY_EXISTS) |

When the aside folder is deleted and a file *later in the walk* is held open, the delete fails with `0x80070020`
after files earlier in the walk are already gone. What is left is a half-deleted folder under its old name.

The values were measured again on `windows-latest` (CI run `49610465768`, commit `f5cce9d`, BHV-RESTORE-048),
and every one matched the local run:

| Scenario | Exception type and HResult | Retried by a folder move |
|----------|----------------------------|--------------------------|
| A file held open inside the folder, move | `IOException` `0x80070005` | yes |
| A child process with its working directory inside, move | `IOException` `0x80070020` | yes |
| The parent folder denies the user, move | `IOException` `0x80070005` | yes |
| A held file behind a directory symlink, move of the resolved target | `IOException` `0x80070005` | yes |
| Move-in onto a recreated live folder | `IOException` `0x800700B7` | no |
| Delete of a tree with a held second file, the first already gone | `IOException` `0x80070020` | (delete keeps its own set) |

`PhysicalFileOperations` retries `MoveDirectoryAsync` when `HResult & 0xFFFF` is `0x05`, `0x20` or `0x21`
(BHV-RESTORE-060). Every other operation, the tree delete included, keeps the two sharing codes. A lasting ACL
denial shares `0x80070005` with a held file, so it is retried too and reported after about 0.8 s.

## Why it happens

- Renaming a folder needs the folder opened with delete access. Windows refuses that while any handle below it is
  open, and it reports the refusal as ACCESS_DENIED, not as a sharing violation. A share mode on the file handle does
  not change this. .NET throws `0x80070005` from a move as `IOException`, not as `UnauthorizedAccessException`.
- A process working directory is a handle on the folder itself, so it shows up as a sharing violation.
- A tree delete is many calls, one per entry. A failure part-way leaves every earlier deletion done.

## What works

- Classify move and delete failures by `HResult & 0xFFFF`, never by exception type.
- Put 5 (ACCESS_DENIED) in the bounded retry set for folder moves, beside 32 and 33. Handle-based causes cannot be
  told apart from a real permission error without a handle query, and the retry is capped (about 0.8 s).
- A lasting 5 or 32 on the move aside means "close the game, or anything else using this folder, and try again".
- Before deleting the aside folder, rename it to a name that only ever means "being deleted". Then a folder still
  named as the old saves is always complete, and recovery never offers to put back a half-deleted set.

## Rebuild checklist

- [ ] The retry set of `PhysicalFileOperations` includes `0x80070005` for `MoveDirectoryAsync` (RST-12).
- [ ] The recovery state table never offers "Put old saves back" from a folder whose deletion may have started
      (RST-07, RST-08).
- [ ] The "live + old + new" state is reached in a test by injecting `0x800700B7` on the move in.

## Distilled from

- The restore swap spike, commit `f9d07f6`; its raw output is kept beside the spike's README.
- `.planning/research/PITFALLS.md` P-04 predicted the ACCESS_DENIED code. M-07 assumed a complete old folder
  in the `live + old` state, which the spike shows cannot be relied on.
