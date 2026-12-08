# Returns of plan 01-24

## Index lines

- concepts: - [Archive layout](concepts/archive-layout.md): what is inside a backup archive, files at the root with forward-slash names and no directory entries, how it is verified, and the manifest folder of OD12.
- concepts: - [Archive naming](concepts/archive-naming.md): how v1 names an archive, the timestamp, the `-pre-restore`, `-partial` and `-N` suffixes, the collision ladder and how a name is read back.
- concepts: - [Known folders](concepts/known-folders.md): why templates use the `%DOCUMENTS%` and `%SAVEDGAMES%` pseudo-variables, how they are resolved and converted back, and why `%USERPROFILE%` is wrong on a relocated machine.
- concepts: - [Reparse points](concepts/reparse-points.md): how junctions, symlinks and OneDrive cloud placeholders differ and how v1 treats each, with the two limits OD17 leaves to v2.
- concepts: - [Threading and progress](concepts/threading-and-progress.md): how v1 keeps filesystem work off the UI thread, with Task.Run around synchronous services, progress reporters built on the UI thread and dialogs marshalled by one service.
- concepts: - [Wall-clock comparison](concepts/wall-clock-comparison.md): how the save-versus-backup verdict compares two local wall-clock times, the restored-archive hint and the cases where the clock misleads.
- sources: - [Karpathy's LLM-wiki pattern](sources/karpathy-llm-wiki.md): the three layers, the three operations and the index and log files this wiki is built on.
- sources: - [Open Knowledge Format frontmatter](sources/okf-frontmatter.md): the type, description and status fields this wiki adopts from the format, pinned to the v0.3 naming.
- sources: - [Keystone's wiki](sources/keystone-wiki.md): the working wiki and lint script this one is adapted from, and what was kept and changed.
- sources: - [.NET ZIP and file APIs](sources/dotnet-zip-and-file-apis.md): the Microsoft Learn pages on ZIP extraction, entry-name encoding and the entry last-write-time limits.
- sources: - [Windows reparse points and cloud files](sources/windows-reparse-points-and-cloud-files.md): Microsoft's placeholder guidance and a user report on what opening a OneDrive placeholder does.
- sources: - [Ludusavi](sources/ludusavi.md): an open-source game save backup tool, read as peer precedent for skip-if-unchanged, change status, validation and restore guards.

## Log lines

## [2026-12-08] create | source summaries

Created six pages under `sources/`, one per external reference the wiki relies on: `sources/karpathy-llm-wiki.md`, `sources/okf-frontmatter.md` and `sources/keystone-wiki.md` (the origin of the wiki's shape, each linking to `about.md`), `sources/dotnet-zip-and-file-apis.md` and `sources/windows-reparse-points-and-cloud-files.md` (each linked from `concepts/archive-layout.md` and `concepts/reparse-points.md` respectively) and `sources/ludusavi.md` (peer precedent, cited by no page as a source). Each gives its URL or says none is recorded, when it was consulted, a summary in the wiki's own words and what the wiki took from it. Pages touched: the six new source pages, with a link added to each of `concepts/archive-layout.md` and `concepts/reparse-points.md`.

## [2026-12-08] create | concept pages

Created six concept pages that the behaviour pages and the other returns point at: `concepts/archive-naming.md` (name format, the `-pre-restore`, `-partial` and `-N` suffixes, the 100-name collision ladder, how a name is read back, notes for OD8, OD12 and OD15), `concepts/archive-layout.md` (files at the archive root, no directory entries, entry times, what the walk leaves out, verification, the OD12 manifest folder), `concepts/reparse-points.md` (junction, symlink and OneDrive placeholder, the `LinkTarget` test, and the two limits of the rule that OD17 leaves to v2), `concepts/known-folders.md` (the two pseudo-variables, their resolution and the longest-match conversion back), `concepts/threading-and-progress.md` (v1's threading arrangement and the test host without a synchronization context) and `concepts/wall-clock-comparison.md` (the eight-step verdict rule and the restored-archive hint). All cite v1 code at `v1.0.2`. Pages touched: the six new concept pages.

## Unmapped rows

## Invariant links
