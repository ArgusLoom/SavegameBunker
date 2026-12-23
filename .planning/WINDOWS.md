---
schema_version: 1
open_count: 2
waived_count: 0
fixed_count: 1
total_count: 3
last_updated: 2026-12-23T08:00:34.371Z
---

# Broken Windows Ledger

> Cross-phase defect register. With `workflow.windows_enforce` enabled, `/gsd-ship` blocks while `open_count > 0`.
> Waive with `gsd-tools windows waive <id> "<reason>"` (reason required).
> Mark fixed with `gsd-tools windows fixed <id>`.

| id | phase | kind | file | line | description | status | reason | recorded_at | resolved_at |
|----|-------|------|------|------|-------------|--------|--------|-------------|-------------|
| 1 | 07 | deviation | src/SavegameBunker.App/ViewModels/RowListViewModel.cs |  | Leftover-folder warnings set at the start are dropped by a later Refresh (rows reload) until the next start; 07-10 only asks for them at the start | open |  | 2026-12-17T22:55:21.997Z |  |
| 2 | 08 | stub | src/SavegameBunker.App/ViewModels/AddGameViewModel.cs |  | IdMessage is bound but never set; an unusable or taken name has no words until 08-02 | fixed |  | 2026-12-22T22:39:47.887Z | 2026-12-23T05:10:14.107Z |
| 3 | 08 | unrun-verify | src/SavegameBunker.App/ViewModels/FindGamesFlow.cs |  | Find games not checked in the real app with a hit (results dialog, add, Cancel, Esc) | open |  | 2026-12-23T08:00:34.371Z |  |

````json
[
  {
    "id": 1,
    "kind": "deviation",
    "phase": "07",
    "file": "src/SavegameBunker.App/ViewModels/RowListViewModel.cs",
    "line": null,
    "description": "Leftover-folder warnings set at the start are dropped by a later Refresh (rows reload) until the next start; 07-10 only asks for them at the start",
    "status": "open",
    "reason": "",
    "recorded_at": "2026-12-17T22:55:21.997Z",
    "resolved_at": null,
    "milestone": "v2.0"
  },
  {
    "id": 2,
    "kind": "stub",
    "phase": "08",
    "file": "src/SavegameBunker.App/ViewModels/AddGameViewModel.cs",
    "line": null,
    "description": "IdMessage is bound but never set; an unusable or taken name has no words until 08-02",
    "status": "fixed",
    "reason": "",
    "recorded_at": "2026-12-22T22:39:47.887Z",
    "resolved_at": "2026-12-23T05:10:14.107Z",
    "milestone": "v2.0"
  },
  {
    "id": 3,
    "kind": "unrun-verify",
    "phase": "08",
    "file": "src/SavegameBunker.App/ViewModels/FindGamesFlow.cs",
    "line": null,
    "description": "Find games not checked in the real app with a hit (results dialog, add, Cancel, Esc)",
    "status": "open",
    "reason": "",
    "recorded_at": "2026-12-23T08:00:34.371Z",
    "resolved_at": null,
    "milestone": "v2.0"
  }
]
````
