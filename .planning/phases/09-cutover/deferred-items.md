## Deferred Items

- Language switch of the guide depends on the folder the download was unpacked to
  status: open
  **What:** `docs/userguide/overrides/partials/alternate.html` replaces the first `/en/` or `/de/` segment of
  the page path. If a folder above `help/` is named `en` or `de`, the switch changes that folder instead and
  the page is not found. Seen by reading the script during 09-10, not tried. The file predates this plan.
