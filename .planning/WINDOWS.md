---
schema_version: 1
open_count: 1
waived_count: 0
fixed_count: 0
total_count: 1
last_updated: 2026-12-17T22:55:21.997Z
---

# Broken Windows Ledger

> Cross-phase defect register. With `workflow.windows_enforce` enabled, `/gsd-ship` blocks while `open_count > 0`.
> Waive with `gsd-tools windows waive <id> "<reason>"` (reason required).
> Mark fixed with `gsd-tools windows fixed <id>`.

| id | phase | kind | file | line | description | status | reason | recorded_at | resolved_at |
|----|-------|------|------|------|-------------|--------|--------|-------------|-------------|
| 1 | 07 | deviation | src/SavegameBunker.App/ViewModels/RowListViewModel.cs |  | Leftover-folder warnings set at the start are dropped by a later Refresh (rows reload) until the next start; 07-10 only asks for them at the start | open |  | 2026-12-17T22:55:21.997Z |  |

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
  }
]
````
