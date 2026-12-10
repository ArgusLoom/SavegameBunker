---
phase: 02-skeleton-and-contracts
plan: 09
subsystem: leaf-copies
tags: [known-games, embedded-resource, wiki-url, reparse-rules, leaf-copy, arch-07]

requires:
  - phase: 02-skeleton-and-contracts
    provides: "EngineServices.Create(KnownFolderValues).Paths.Resolve and GameId.IsValid (02-01, 02-07), the read-only API list and ban lists (02-03), TempFolder (02-08)"
provides:
  - "Core KnownGames: KnownGame record, KnownGamesCatalog (All, Find, FindExact) over an embedded known-games.json"
  - "WikiUrl (HostPrefix, IsAllowed, ForGame) and ReparseRules (IsFileLink, IsDirectoryLink) in Core"
  - "21 KnownGamesCatalogTests, 4 WikiUrlTests (4 methods, 10 cases), 6 ReparseRulesTests, green on Windows and Linux"
affects: [02-10, phase-3, phase-4, phase-8]

plan_head_before: 69d218b411cc597a627a9fb52b945d76c6332130
plan_head_after: 85e190ec9eb0f79a9f6cbd57ebb96d2ea686affa

actuals:
  tokens: 8000
  tasks: 2
  commits: 2

tech-stack:
  added: []
  patterns:
    - "Embedded JSON resource with a fixed LogicalName, read with System.Text.Json; a corrupt or missing resource degrades to an empty table"
    - "Out parameter replaced by a nullable return (FindExact) to satisfy the Core no-out rule"
    - "Link detection through ResolveLinkTarget, a read-only API on the allow-list; an unreadable path throws and is never read as content, link or empty"

key-files:
  created:
    - src/SavegameBunker.Core/KnownGames/KnownGame.cs
    - src/SavegameBunker.Core/KnownGames/KnownGamesCatalog.cs
    - src/SavegameBunker.Core/KnownGames/known-games.json
    - src/SavegameBunker.Core/KnownGames/WikiUrl.cs
    - src/SavegameBunker.Core/IO/ReparseRules.cs
    - tests/SavegameBunker.Core.Tests/KnownGames/KnownGamesCatalogTests.cs
    - tests/SavegameBunker.Core.Tests/KnownGames/WikiUrlTests.cs
    - tests/SavegameBunker.Core.Tests/IO/ReparseRulesTests.cs
  modified:
    - src/SavegameBunker.Core/SavegameBunker.Core.csproj
    - src/.editorconfig
    - tests/.editorconfig

key-decisions:
  - "WikiUrl keeps v1's IsAllowed next to ForGame: three of the four ported v1 tests assert it and the App's OpenHttps needs the same allowlist"
  - "ReparseRules does not catch IO exceptions: the caller reports an unreadable path, it is never classified as content, link or empty (BAK-08)"
  - "KnownGame.Id stays a string checked by test (plan assumption); Aliases is IReadOnlyList<string>"

requirements-completed: [ARCH-07]

coverage:
  - id: D1
    description: "known-games.json is an embedded Core resource, byte-identical to the legacy file, loaded without filesystem access"
    requirement: ARCH-07
    verification:
      - kind: unit
        ref: "tests/SavegameBunker.Core.Tests/KnownGames/KnownGamesCatalogTests.cs#The_embedded_table_is_byte_identical_to_the_reviewed_legacy_file"
        status: pass
    human_judgment: false
  - id: D2
    description: "The 20 v1.0.2 catalog tests run against the v2 types; FindExact has no out parameter; every id passes GameId.IsValid and every template resolves through PathResolver"
    requirement: ARCH-07
    verification:
      - kind: unit
        ref: "KnownGamesCatalogTests: 22 passed on Windows, 22 passed on Linux"
        status: pass
    human_judgment: false
  - id: D3
    description: "WikiUrl.ForGame builds only https://www.pcgamingwiki.com/ URLs with the trimmed name percent-encoded"
    requirement: ARCH-07
    verification:
      - kind: unit
        ref: "tests/SavegameBunker.Core.Tests/KnownGames/WikiUrlTests.cs"
        status: pass
    human_judgment: false
  - id: D4
    description: "ReparseRules tells a symlink or junction from a reparse-flagged placeholder by resolving the link target; HasAnyFile and the overlap logic are not copied"
    requirement: ARCH-07
    verification:
      - kind: unit
        ref: "tests/SavegameBunker.Core.Tests/IO/ReparseRulesTests.cs (Windows: 3 pass for plain, placeholder and junction cases, 3 symlink cases skip; Linux: 5 pass, junction skips)"
        status: pass
    human_judgment: false

duration: ~5 min
completed: 2026-12-10
status: complete
---

# Phase 2 Plan 09: Known games, wiki URL and reparse rules Summary

**The known-games table embedded in Core (byte-identical to the legacy file) with v1's ranking lookup and a null-returning FindExact, the PCGamingWiki URL builder, and ReparseRules that resolve the link target through read-only APIs, with the v1.0.2 tests ported and green on Windows and Linux**

## Performance

- **Duration:** about 5 min of wall clock (measured from the plan's start epoch)
- **Completed:** 2026-12-10
- **Tasks:** 2
- **Files:** 11 changed (1803 insertions), 8 created

## Accomplishments

- `known-games.json` is copied with `Copy-Item` semantics (`cmp` identical) and embedded under the fixed name `SavegameBunker.Core.KnownGames.known-games.json`. A test hashes the embedded stream against `legacy/SavegameBunker/Data/known-games.json` (T-02-28), so a later edit to either side fails.
- `KnownGamesCatalog` keeps v1's load-once, comment-tolerant JSON read and ranking (earliest match first, then name). `FindExact` returns the entry or null, with the same tie rule (two entries sharing an alias give null). The bare `catch` of v1 became `JsonException or IOException or NotSupportedException`.
- The ported catalog tests keep every v1 name; calls changed only to `FindExact`, `GameId.IsValid` and `EngineServices.Create(<synthetic KnownFolderValues under the temp path>).Paths.Resolve`. The template test runs on Linux because the synthetic folders are rooted there.
- `WikiUrl.ForGame` is v1's `Search`: fixed `https://www.pcgamingwiki.com/` prefix, trimmed name through `Uri.EscapeDataString` (T-02-29).
- `ReparseRules.IsFileLink` and `IsDirectoryLink` apply the attribute gate first, then `File`/`Directory.ResolveLinkTarget(path, false)`. A reparse-flagged path with no target (the cloud placeholder case) stays content, covered by a test that passes the flag for a plain file and folder.

## Task Commits

1. **Task 1 (tracer): embedded table, KnownGame, KnownGamesCatalog, ported tests** - `b588b78` (feat)
2. **Task 2: WikiUrl, ReparseRules, their tests, two scoped analyzer entries** - `85e190e` (feat)

**Plan metadata:** the docs commit that carries this file.

Tracer gate (Task 1): auto mode is off and `<verify>` is automated-only, so the verify chain (Windows filter run, then the Linux leg with a 22 of 22 TRX) was run end to end before Task 2; tracer verified end-to-end, expanding.

## Decisions Made

- `WikiUrl.IsAllowed` stays (see deviation 2). `ReparseRules` lets IO exceptions propagate and documents why.
- `KnownGame` is a sealed record with init-only properties and v1's defaults; JSON keys bind case-insensitively, so no `JsonPropertyName` attributes are needed.

## Deviations from Plan

### Auto-fixed Issues

**1. [Rule 3 - Blocking] Analyzer findings under strict build**
- **Found during:** Tasks 1 and 2 builds
- **Issue:** CA1062 on `Find` and `FindExact` (public string parameter used before a null check), CA1861 on two array literals in the ported tests, CA1054 on `WikiUrl.IsAllowed(string?)` and on the ported refusal theory.
- **Fix:** `ArgumentNullException.ThrowIfNull(query)` in both lookups; the two arrays became `static readonly` fields; CA1054 is scoped off for `WikiUrl.cs` in `src/.editorconfig` and for `WikiUrlTests.cs` in `tests/.editorconfig`, each with a reason line (the allowlist must accept raw strings, including null and hostile text, and answer false; a `Uri` parameter would throw on exactly those inputs). Both `.editorconfig` files are not in the plan's file list.
- **Committed in:** `b588b78`, `85e190e`

**2. [Rule 2 - Missing functionality] WikiUrl.IsAllowed kept**
- **Found during:** Task 2
- **Issue:** the plan names `HostPrefix` and `ForGame` only, but three of the four v1 WikiUrlTests (allowlist, case-insensitivity, refusals) assert `IsAllowed`, and the plan says to keep names and assertions.
- **Fix:** `IsAllowed` is copied unchanged beside `ForGame`; the App's `OpenHttps` needs this allowlist anyway. The four ported test methods expand to 10 cases.
- **Committed in:** `85e190e`

**3. [Plan interpretation] Ranking test adapted to the trimmed table**
- **Found during:** Task 1
- **Issue:** `Earlier_match_position_ranks_first_and_ties_break_alphabetically` pinned v1.0.2's eight results for "war". The shipped table (1015 entries, per the owner's trim) now has more than eight entries tying at match index 0, so the old list no longer holds and the page is filled by the alphabetical tie-break alone.
- **Fix:** the expected list is the current table's top eight (`Total War: WARHAMMER II` via its alias first, then the alphabetical index-0 ties). To keep the assertion's intent, position-before-name is also asserted in the same test over an explicit table through the internal `Rank`, with an alias match and an equal-position pair.
- **Committed in:** `b588b78`

### Plan interpretations and additions

- **Test helper duplicated:** `ReparseRulesTests` carries its own `CreateJunction` (mklink) because the one in `PhysicalFileOperationsTests` is private and editing that file is outside the plan.
- **Symlink cases on this host:** the three file/directory symlink tests skip on Windows without the symlink privilege (`platform: symlink could not be created`) and run live on the Linux leg; the junction test runs live on Windows and skips on Linux (`platform: junction ...`).
- **Test counts:** `KnownGamesCatalogTests` has 21 attribute lines (20 ported plus the byte-identity fact), 22 results because of the two-row theory.
- **Stale ledger:** `.git/gsd-plan-head-before-02-09` was overwritten with the real pre-plan HEAD `69d218b` before the first commit.
- **Wiki:** no page changed. The `leaf-copy` rows for `KnownGamesCatalogTests` and `WikiUrlTests` in `docs/wiki/behaviors/unmapped-v1-tests.md` already point at this phase; `lint-wiki.ps1` reports 0 errors.

---

**Total deviations:** 2 auto-fixed (1 Rule 3, 1 Rule 2) plus 1 plan interpretation and 4 additions. **Impact on plan:** no contract shape changed; one public member (`IsAllowed`) added to what the artifact list names.

## Issues Encountered

None beyond the deviations. `dotnet test SavegameBunker.sln -c Release`: Acceptance 148 passed (267 skipped, pending slices), App.Tests 39 passed (6 skipped), Acceptance.V1 348 passed (25 skipped), Core.Tests 399 passed (9 skipped), 0 failures; build 0 warnings; `lint-wiki.ps1` 0 errors. Linux leg: catalog 22 of 22; URL and reparse 16 passed, 1 skipped (junction), skip gate clean.

## Known Stubs

None. No stub patterns in the created files.

## Threat Flags

None. New surface is the embedded table and the URL builder the threat model covers (T-02-28, T-02-29); `ReparseRules` only reads. No endpoint, auth path or schema was added.

## Next Phase Readiness

Ready for 02-10, the last plan declaring ARCH-07 (App-side leaves). Hand-off: phase 4's Snapshot owns `IsProvablyEmpty` and must treat a `ReparseRules` IO exception as unreadable, not as content or empty; Add Game (phase 3) and Scan (phase 8) call `KnownGamesCatalog.FindExact`/`Find` and `WikiUrl.ForGame`, and the App opens the URL only after `WikiUrl.IsAllowed`.

## Self-Check: PASSED

All eight created files exist; commits b588b78 and 85e190e are ancestors of HEAD; `plan_head_before..HEAD` counts 2 commits; `grep -c HasAnyFile` on ReparseRules prints 1 (the doc remark), `grep -c 'https://www.pcgamingwiki.com/'` on WikiUrl prints 1; the Linux TRX has 22 passed results for the catalog and no failed outcome.
