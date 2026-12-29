---
type: concept
description: "What the v2.0 requirement ids cited in code, tests and wiki stand for, one line each"
last_verified: 2026-12-29
status: stable
applies_to: v2
sources:
  - SPEC.md
  - docs/DECISIONS.md
---

# Requirement ids

Code comments, tests and wiki pages cite the requirements of the v2.0 rebuild by id. This table says what each id
asked for. It is a key for reading them, not a second specification: behaviour is in [SPEC.md](../../../SPEC.md),
reasons are in [Design decisions](../../DECISIONS.md), and where a line here and SPEC differ, SPEC wins. Ids of the
form `OD<n>` are resolved in [Design decisions](../../DECISIONS.md#owner-decisions-od-numbers).

## Knowledge capture

| Id | Requirement |
|----|-------------|
| KNOW-01 | The wiki exists and every claim cites the v1.0.2 tag, a commit or a document |
| KNOW-02 | The wiki lint runs in CI and fails on an unresolved behaviour id |
| KNOW-03 | The acceptance suite talks only to the slice interfaces of its driver |
| KNOW-04 | Every v1 test that pins engine behaviour was ported with a behaviour id and passed against v1 |
| KNOW-05 | The v1 driver derived outcomes from results and disk state, not from message text |
| KNOW-06 | The v1 test inventory is recorded, with a reason for every test not ported |
| KNOW-07 | A fixture corpus of v1 archives, games lists and hostile entry names |
| KNOW-08 | Layout generators for links, locks, denied access and overlap; an unsupported layout is a `platform:` skip |
| KNOW-09 | A CI gate fails on a skip reason it does not know |
| KNOW-10 | A feature inventory of v1 and a UI acceptance script |

## Structure and contracts

| Id | Requirement |
|----|-------------|
| ARCH-01 | v1 is kept apart from the v2 build rules (its tree was removed at the cutover) |
| ARCH-02 | A portable Core and a WPF App, held apart by an architecture test |
| ARCH-03 | Warnings are errors at a fixed analysis level |
| ARCH-04 | Banned APIs: file changes outside `IFileOperations`, wall-clock reads, `MessageBox`, registry, WPF types in view models |
| ARCH-05 | Tests prove the ban lists: entries resolve, no mutator is missed, exemptions equal an allowlist, a violating build fails |
| ARCH-06 | CI runs the portable suites on Linux and Windows and the App tests on Windows |
| ARCH-07 | Proven leaf code of v1 was copied and adapted; the overlap exclusion of the v1 walk was not |
| ARCH-08 | The project instructions state the two-package rule with its exceptions |
| CONT-01 | A game id is validated when built, so no path from it leaves the backup folder |
| CONT-02 | An archive name parses into time, kind and sequence and is sorted by its own comparer |
| CONT-03 | One entry-path validator and one path comparer for backup and restore |
| CONT-04 | Services return typed outcomes and error codes, never text; every code has a string |
| CONT-05 | All time comes from `TimeProvider` |
| CONT-06 | Every service takes a cancellation token; cancelled is an outcome, and cleanup is not cancelled |
| CONT-07 | Progress carries the operation id and is throttled by its producer |
| CONT-08 | `IFileOperations` holds every mutation; a fault-injecting wrapper fails at the N-th one |
| CONT-09 | One canonical-path interface, with a Windows and a portable implementation |
| CONT-10 | Snapshot, diff and safety-copy results are fixed contracts |
| CONT-11 | A single-slot operation queue and one wiring function for the engine |
| CONT-12 | A slice not yet built was a `pending:` skip |

## Games list and configuration

| Id | Requirement |
|----|-------------|
| CAT-01 | An absent games list is seeded, a malformed one reported and left alone |
| CAT-02 | A games list whose folder is missing is reported, never seeded; no other list is chosen silently |
| CAT-03 | Backup, archive and save folders may not overlap, checked on resolved paths before every use |
| CAT-04 | The overlap verdict is Overlap, Disjoint or Unknown, resolved off the UI thread with a time limit |
| CAT-05 | A save of the games list never overwrites an edit made outside the app |
| CAT-06 | A second copy of the app says so and exits |

## Backup and status

| Id | Requirement |
|----|-------------|
| BAK-01 | Every new archive carries a list of files with lengths, times and SHA-256 |
| BAK-02 | That list comes from the bytes packed, not from the walk |
| BAK-03 | Archives are staged, flushed and renamed without overwrite |
| BAK-04 | Verification reads every entry and checks it against the list |
| BAK-05 | A `.savegamebunker` folder in the saves is never packed, and is named |
| BAK-06 | An unchanged game gets no new archive, decided by SHA-256 only |
| BAK-07 | "Back up anyway" skips the reuse, never the verification |
| BAK-08 | A partial backup is named as such with the files; access denied is not empty |
| BAK-09 | Status compares path, length and time without opening any file |
| BAK-10 | A proof of equal content is remembered across launches |
| BAK-11 | Every archive v1 could restore is still listed and restored |
| BAK-12 | Archives are read with shared access; offline cloud and locked are told apart |
| BAK-13 | The scan for known games adds several at once |
| BAK-14 | A newest partial backup counts as needing a backup |
| BAK-15 | Backups can be copied to a new folder, verified, keeping the originals |

## Restore and recovery

| Id | Requirement |
|----|-------------|
| RST-01 | Restore asks before anything is written and never deletes an archive |
| RST-02 | It continues only after a safety copy, and stops before any write on an unreadable file |
| RST-03 | Its own extractor, into a staging folder, verified against the list; a broken list fails closed |
| RST-04 | Move aside, then move in, at the resolved target of a link; the link is never moved |
| RST-05 | The result names the safety copy |
| RST-06 | A write-once journal is flushed before the first change |
| RST-07 | Recovery is a pure function with a [state table](recovery-state-table.md) and a totality test |
| RST-08 | The interrupted-restore question offers only what the state allows |
| RST-09 | An old folder is removed without asking only when the safety copy provably holds it |
| RST-10 | Leftover folders are reported and never swept |
| RST-11 | Crash tests fail every mutating call of backup, restore and games-list write in turn |
| RST-12 | Moves and deletes retry only on recorded transient codes; a failed cleanup is success with a leftover |
| RST-13 | Restore can be cancelled between stages, not during the swap |

## Design, application and release

| Id | Requirement |
|----|-------------|
| DSGN-01 | An inventory and review of every v1 window |
| DSGN-02 | Variants of the main window, one chosen by the owner |
| DSGN-03 | A [UI specification](../../UI-SPEC.md) for every window and text |
| APP-01 | Command enablement follows the operation queue |
| APP-02 | Small view models that name no WPF type |
| APP-03 | The main window with one-click backup and restore, Ctrl+B and Ctrl+R, and a summary |
| APP-04 | A bulk run and a single backup can be cancelled |
| APP-05 | Progress shows the phase, bytes and throughput |
| APP-06 | Closing during an operation asks; a bulk run ends with one count per outcome |
| APP-07 | An overlapping layout is explained on the row with one guided fix |
| APP-08 | A change of backup folder offers to copy the archives |
| APP-09 | Window state and last games list persist in `settings.json`; bad entries fall back |
| APP-10 | A rotated log file, opened from About |
| APP-11 | Startup reminder and backup-folder check; usable within a second with 100 games |
| APP-12 | App tests for the behaviour where order matters |
| APP-13 | Add a game, scan, restore picker with delete, change a save folder, About, theme |
| APP-14 | Every dialog works at 125 to 150 % scaling |
| REL-01 | The public documents describe v2 and its limits |
| REL-02 | A deterministic release build |
| REL-03 | 1.0.x stays downloadable and the way back is described |
| REL-04 | The acceptance suite and the UI script pass at release |
