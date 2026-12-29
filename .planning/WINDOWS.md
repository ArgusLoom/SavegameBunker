---
schema_version: 1
open_count: 0
waived_count: 1
fixed_count: 5
total_count: 6
last_updated: 2026-12-29T13:29:52.589Z
---

# Broken Windows Ledger

> Cross-phase defect register. With `workflow.windows_enforce` enabled, `/gsd-ship` blocks while `open_count > 0`.
> Waive with `gsd-tools windows waive <id> "<reason>"` (reason required).
> Mark fixed with `gsd-tools windows fixed <id>`.

| id | phase | kind | file | line | description | status | reason | recorded_at | resolved_at |
|----|-------|------|------|------|-------------|--------|--------|-------------|-------------|
| 1 | 07 | deviation | src/SavegameBunker.App/ViewModels/RowListViewModel.cs |  | Leftover-folder warnings set at the start are dropped by a later Refresh (rows reload) until the next start; 07-10 only asks for them at the start | fixed |  | 2026-12-17T22:55:21.997Z | 2026-12-29T13:29:50.113Z |
| 2 | 08 | stub | src/SavegameBunker.App/ViewModels/AddGameViewModel.cs |  | IdMessage is bound but never set; an unusable or taken name has no words until 08-02 | fixed |  | 2026-12-22T22:39:47.887Z | 2026-12-23T05:10:14.107Z |
| 3 | 08 | unrun-verify | src/SavegameBunker.App/ViewModels/FindGamesFlow.cs |  | Find games not checked in the real app with a hit (results dialog, add, Cancel, Esc) | fixed |  | 2026-12-23T08:00:34.371Z | 2026-12-29T13:29:50.751Z |
| 4 | 08 | unrun-verify | src/SavegameBunker.App/Infrastructure/ThemeApplier.cs |  | Theme switch not checked with a real change of the Windows light or dark setting (chosen theme stays, Follow Windows follows) | fixed |  | 2026-12-23T11:48:13.543Z | 2026-12-29T13:29:51.357Z |
| 5 | 08 | unrun-verify | src/SavegameBunker.App/Views/AboutView.xaml |  | No real start of the user guide from About was made: the browser or the help file for the offline guide is an owner check (08-14) | fixed |  | 2026-12-23T12:18:20.144Z | 2026-12-29T13:29:51.994Z |
| 6 | 08 | unrun-verify | src/SavegameBunker.App/Views/AboutView.xaml |  | Whether a screen reader speaks the line of the user guide link in About is an owner check (08-14) | waived | Screen-reader support is not part of 2.0 (SPEC, Not supported) | 2026-12-23T12:18:20.810Z | 2026-12-29T13:29:52.589Z |

````json
[
  {
    "id": 1,
    "kind": "deviation",
    "phase": "07",
    "file": "src/SavegameBunker.App/ViewModels/RowListViewModel.cs",
    "line": null,
    "description": "Leftover-folder warnings set at the start are dropped by a later Refresh (rows reload) until the next start; 07-10 only asks for them at the start",
    "status": "fixed",
    "reason": "",
    "recorded_at": "2026-12-17T22:55:21.997Z",
    "resolved_at": "2026-12-29T13:29:50.113Z",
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
    "status": "fixed",
    "reason": "",
    "recorded_at": "2026-12-23T08:00:34.371Z",
    "resolved_at": "2026-12-29T13:29:50.751Z",
    "milestone": "v2.0"
  },
  {
    "id": 4,
    "kind": "unrun-verify",
    "phase": "08",
    "file": "src/SavegameBunker.App/Infrastructure/ThemeApplier.cs",
    "line": null,
    "description": "Theme switch not checked with a real change of the Windows light or dark setting (chosen theme stays, Follow Windows follows)",
    "status": "fixed",
    "reason": "",
    "recorded_at": "2026-12-23T11:48:13.543Z",
    "resolved_at": "2026-12-29T13:29:51.357Z",
    "milestone": "v2.0"
  },
  {
    "id": 5,
    "kind": "unrun-verify",
    "phase": "08",
    "file": "src/SavegameBunker.App/Views/AboutView.xaml",
    "line": null,
    "description": "No real start of the user guide from About was made: the browser or the help file for the offline guide is an owner check (08-14)",
    "status": "fixed",
    "reason": "",
    "recorded_at": "2026-12-23T12:18:20.144Z",
    "resolved_at": "2026-12-29T13:29:51.994Z",
    "milestone": "v2.0"
  },
  {
    "id": 6,
    "kind": "unrun-verify",
    "phase": "08",
    "file": "src/SavegameBunker.App/Views/AboutView.xaml",
    "line": null,
    "description": "Whether a screen reader speaks the line of the user guide link in About is an owner check (08-14)",
    "status": "waived",
    "reason": "Screen-reader support is not part of 2.0 (SPEC, Not supported)",
    "recorded_at": "2026-12-23T12:18:20.810Z",
    "resolved_at": "2026-12-29T13:29:52.589Z",
    "milestone": "v2.0"
  }
]
````
