# Capture scripts for the v1 screenshot inventory

These scripts drive the v1 app (`v1.0.2`) through UI Automation and save one PNG per state into
`../screenshots`. They exist so the inventory can be refreshed, not as a test.

- `setup.ps1 -Root <folder>` builds a demo catalog of six fictional games (`demo.json`) and an
  empty catalog (`empty.json`) with save folders and backups that produce every status v1 shows.
- `tour.ps1 -Theme dark|light` launches the app on `S:/demo.json`, walks the states and captures
  each window with `PrintWindow`, so other windows on the desktop never end up in a picture.
  The light run skips the states that write backups.
- `cap.ps1` holds the helpers both use.

Run from PowerShell 7 after `dotnet build src/SavegameBunker -c Release`:

```powershell
subst S: <folder>                      # hides the real path, which contains the user name
pwsh -File setup.ps1 -Root <folder>
pwsh -File tour.ps1 -Theme dark
pwsh -File setup.ps1 -Root <folder>    # fresh data for the second run
pwsh -File tour.ps1 -Theme light
subst S: /D
```

Limits: popups that close when the window loses focus (the row "More actions" menu and the name
suggestions in Add Game) cannot be captured without moving keyboard focus, and the screen scale
is whatever Windows uses (the 2026-12-09 run was at 150 %).
