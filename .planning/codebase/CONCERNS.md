---
last_mapped_commit: a901839af973db327fd11d7a880b048a02631b8a
last_mapped_at: 2026-12-21
---
# Concerns

**Analysis Date:** 2026-12-21, after the interim review of Phase 7. The v1 audit this file held before
is kept at tag `v1.0.2` (`.planning/codebase/CONCERNS.md@v1.0.2`), which the wiki cites.

## Engine (Core)

No known way to lose, overwrite or corrupt a save folder or a backup. The interim review read the
backup, restore and relocation paths adversarially; the restore deletes the old folder only when the
safety copy provably holds every file of it.

## App layer

- **Constructor coupling.** The split of `ShellViewModel` (3947fc1, e765d94) cut the file to 698 lines,
  but `ShellStartup` takes 28 constructor parameters and `ShellActions` 21, most of them callbacks into
  the shell. Phase 8 should add its flows as their own classes and not widen these two.
- **Waits on `Drained` that also wait for the re-run sweep.** `RootChangeFlow` waits for `Queue.Drained`
  after a copy before it switches the folder (`RootChangeFlow.cs`, `CopyAsync`), and `ShellActions.StartWhenIdleAsync`
  does the same after the first-folder write. Both wait until the whole status sweep has run again. A
  delay, not a loss; `Queue.UserWorkEnded` is the wait that ends with the user operation.
- **Not yet reviewed formally:** plans 07-08 to 07-13. The formal review `07-REVIEW-INTERIM.md` covers
  07-01 to 07-07; the 2026-12-21 interim review read the riskiest paths of 07-08 to 07-13 and found the
  three defects fixed in `11887e8`.

## Open product points

- v2 cannot add games before Phase 8, so the window is not usable on an empty catalog; the owner
  acceptance 07-14 waits until after Phase 8.
- A restored v1 archive reads as Changed afterwards (upgrade drill, BHV-BACKUP-355).
- How long the Restore lock of a game with an open journal lasts in a run is an open question for the owner.
- `README.md`, `CHANGELOG.md`, the user guide and the release workflows still describe and ship v1 until Phase 9.

## Process

- `.planning/` holds about 69,000 lines of Markdown against about 33,000 lines of C# and XAML in `src/`. Phase plans and
  summaries are the bulk.

---

*Concerns audit: 2026-12-21*
