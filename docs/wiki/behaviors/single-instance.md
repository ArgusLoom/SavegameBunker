---
type: behavior
description: "A second copy of the app is turned away by a per-user Global mutex, told which games list the first copy has open, and the marker file that carries that name"
last_verified: 2026-12-10
status: stable
applies_to: v2
sources:
  - .planning/MILESTONE-CONTEXT.md
  - .planning/phases/03-catalog/03-CONTEXT.md
  - .planning/spikes/02-catalog-paths-and-mutex/README.md
  - SPEC.md#features
---

# Single instance

Entries for the v2 rule that only one copy of the app runs per Windows user (CAT-06, OD14, OD25). The guard is a
named mutex, `Global\SavegameBunker.<user SID>`, so the rule holds across sessions and two users on one machine do
not block each other. The second copy shows a plain warning box through the one file allowed to call `MessageBoxW`
(OD22), names the games list the first copy has open when it can, and exits with code 0. The name comes from
`open-catalog.txt` under the per-user data folder, which the first copy writes at start and clears at exit. The
tests hold the behaviour; this page maps each ID to its test and does not restate the assertions. Each guard test
takes a mutex name of its own, so a running copy of the app is never disturbed.

### BHV-INSTANCE-001 — A second acquire of a held name returns null
- **Test:** `SingleInstanceGuardTests.A_second_acquire_of_a_held_name_returns_null` (App tests)
- **Why it matters:** CAT-06: the second copy of the app is turned away by the named mutex, so two copies never write one catalog.

### BHV-INSTANCE-002 — After Dispose the name can be acquired again
- **Test:** `SingleInstanceGuardTests.After_Dispose_the_name_can_be_acquired_again` (App tests)
- **Why it matters:** Dispose closes the handle and never calls `ReleaseMutex`, which would throw because this process does not own the mutex. The named object goes away with its last handle.

### BHV-INSTANCE-003 — The guard survives a garbage collection
- **Test:** `SingleInstanceGuardTests.The_guard_survives_a_garbage_collection_after_the_caller_drops_it` (App tests)
- **Why it matters:** A private static root keeps the guard reachable. Without it a collection would close the handle and silently end the protection while the app still runs.

### BHV-INSTANCE-004 — An access-denied owner counts as already running
- **Test:** `SingleInstanceGuardTests.An_access_denied_owner_counts_as_already_running` (App tests)
- **Why it matters:** OD25: an elevated or other-session copy owns the mutex and this process may not open it, which means a copy is running.

### BHV-INSTANCE-005 — The per-user name is the Global prefix and the current SID
- **Test:** `SingleInstanceGuardTests.The_per_user_name_is_the_global_prefix_and_the_current_SID` (App tests)
- **Why it matters:** OD14 and OD25: one copy per user across sessions, and two users on one machine never block each other.

### BHV-INSTANCE-006 — The marker round-trips and a bad marker reads as null
- **Test:** `OpenCatalogMarkerTests.The_marker_round_trips_and_an_absent_oversized_or_multi_line_marker_reads_as_null` (Core tests)
- **Why it matters:** CAT-06: the first copy records the catalog it opened so a second copy can name it. Anything unreadable, oversized or longer than one line is no marker, and the notice then omits the path.

### BHV-INSTANCE-007 — Clearing the marker makes it read as null
- **Test:** `OpenCatalogMarkerTests.Clearing_the_marker_makes_it_read_as_null_and_clearing_an_absent_one_does_not_throw` (Core tests)
- **Why it matters:** The first copy clears the marker at exit, so a later second copy that starts before the next marker is written does not name a previous run's catalog. Clearing is best effort and never throws.
