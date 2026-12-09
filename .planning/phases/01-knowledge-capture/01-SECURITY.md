---
phase: "1"
slug: "knowledge-capture"
status: verified
# threats_open = count of OPEN threats at or above workflow.security_block_on severity (the blocking gate)
threats_open: 0
asvs_level: 1
created: "2026-12-09"
---

# Phase 1 — Security

> Per-phase security contract: threat register, accepted risks, and audit trail.

Phase 1 ships no application code: it adds test projects, PowerShell scripts, CI workflows, fixtures
and wiki pages. The register below is the union of the threat_model blocks of all 24 plans (authored
at plan time). No SUMMARY raised a new threat flag. Verified at ASVS level 1 (grep depth), block on
`high`; the 15 high-severity mitigations were re-checked against `dev/refactoring` on 2026-12-09,
after the phase code review fixes (WR-01 to WR-17), which touched the lint, the skip gate and both workflows.

---

## Trust Boundaries

| Boundary | Description | Data Crossing |
|----------|-------------|---------------|
| NuGet → test projects | three test-only packages enter the build | test, script and CI input; no user data |
| test assembly → v1 internals | IVT exposes internal v1 types to one test assembly | test, script and CI input; no user data |
| v1 result → neutral outcome | V1Driver's mapping decides what a test sees as truth | test, script and CI input; no user data |
| test process → user filesystem | cleanup and ACL changes run with the developer's rights | test, script and CI input; no user data |
| wiki and test text → lint | contributor-controlled text parsed in CI | test, script and CI input; no user data |
| TRX files → gate | produced by the test run, parsed as XML | test, script and CI input; no user data |
| documentation → future implementers | wrong invariants mislead the rebuild | test, script and CI input; no user data |
| crafted hostile archives → test machine | archives built to break extraction | test, script and CI input; no user data |
| v1 error text → PathFailureKind | text mapping decides failure kinds | test, script and CI input; no user data |
| returns files → shared wiki files | parallel plans' output enters index, log and unmapped list | test, script and CI input; no user data |
| catalog file on disk → engine | hand-edited, possibly malformed input | test, script and CI input; no user data |
| save data → archive | user files read and packed | test, script and CI input; no user data |
| known-games table → filesystem probe | templates resolve to real folders | test, script and CI input; no user data |
| none new | documentation only | test, script and CI input; no user data |
| backup folder inside save folder | archives can be packed into archives | test, script and CI input; no user data |
| archive → save folder | archive content replaces user files | test, script and CI input; no user data |
| save folder metadata → status | timestamps and counts drive the comparison | test, script and CI input; no user data |
| planning history → public wiki | local planning notes become public text | test, script and CI input; no user data |
| hostile archive → filesystem | crafted entry names reach v1's restore | test, script and CI input; no user data |
| local gate → CI gate | the same scripts run in GitHub Actions | test, script and CI input; no user data |
| wiki markdown → lint process | page text is data parsed by pwsh | test, script and CI input; no user data |
| trx XML → gate process | test output is data parsed by pwsh | test, script and CI input; no user data |
| GitHub event → workflow `run:` | branch names and PR titles are attacker-controlled text | test, script and CI input; no user data |
| external documentation → wiki | third-party claims enter the knowledge base | test, script and CI input; no user data |

---

## Threat Register

| Threat ID | Category | Component | Severity | Disposition | Mitigation | Status |
|-----------|----------|-----------|----------|-------------|------------|--------|
| T-01-03 | Information disclosure | IVT line | low | accept | Only SavegameBunker.Acceptance.V1 gains access; the assembly is never shipped (plan 01-01) | closed |
| T-01-SC | Tampering | NuGet test packages | high | mitigate | Exact versions pinned (xunit.v3.mtp-off 4.0.4, runner 4.0.2, Test.Sdk 18.12.0); RESEARCH Package Legitimacy Audit marks all three approved [CITED], same publishers as the packages v1 already uses; no shipping package added (plan 01-01) | closed |
| T-01-04 | Repudiation | V1Driver mapping | high | mitigate | Unknown, empty, case-variant and ambiguous text throw UnmappedV1MessageException (Task 3 tests); structured fields are read before any text (plan 01-02) | closed |
| T-01-05 | Tampering | ContractCompletenessTests | medium | mitigate | A contract without exactly one _V1 subclass fails the run, so no test silently runs nowhere (plan 01-02) | closed |
| T-01-SC | Tampering | NuGet | low | accept | No package added in this plan (plan 01-02) | closed |
| T-01-06 | Tampering | TempRoot.Dispose | high | mitigate | Link entries deleted non-recursively; full-path containment check throws on any path outside the root; self-test with a junction to an outside folder proves the target survives (plan 01-03) | closed |
| T-01-07 | Denial of service | Deny ACL layouts | medium | mitigate | ACL reset to inherited before every delete; leftovers recorded; the first `TempRoot.Create` in each test process runs `SweepStale` over `sbk-<8 hex>` roots older than 6 hours (wired in the iteration-2 WR-03 fix, proved by `Create_runs_the_stale_sweep_once_per_process` and `SweepOnce_sweeps_a_stale_root_on_the_first_call_and_leaves_a_later_one_for_the_next_process`) (plan 01-03) | closed |
| T-01-08 | Elevation | junction creation via cmd | medium | mitigate | ProcessStartInfo.ArgumentList, no shell string concatenation of paths (plan 01-03) | closed |
| T-01-SC | Tampering | NuGet | low | accept | No package added (plan 01-03) | closed |
| T-01-09 | Elevation | lint-wiki.ps1 | high | mitigate | Regex parsing only; grep gate forbids Invoke-Expression, iex and scriptblock creation (plan 01-04) | closed |
| T-01-10 | Tampering | link resolution | medium | mitigate | Links resolving outside the repository root are errors; Test-Path -LiteralPath only, no file is opened beyond existence (plan 01-04) | closed |
| T-01-11 | Repudiation | coverage check | medium | mitigate | Double claims, wrong Class.* counts and incomplete ingested sections are errors, so a lost v1 test cannot pass (plan 01-04) | closed |
| T-01-SC | Tampering | packages | low | accept | No package install (plan 01-04) | closed |
| T-01-12 | Repudiation | check-test-skips.ps1 | high | mitigate | Zero results, failed results, unknown or case-variant prefixes, unknown decision IDs and over-allowance pending skips each fail (fixtures) (plan 01-05) | closed |
| T-01-13 | Tampering | TRX XML parsing | low | mitigate | Load through `XmlReader.Create` with `XmlReaderSettings` `DtdProcessing = Prohibit` and `XmlResolver = $null`; parse errors fail the gate naming the file (plan 01-05) | closed |
| T-01-14 | Tampering | baseline worktree | medium | mitigate | Detached worktree outside the repo, removed and pruned; tag hash asserted unchanged (plan 01-05) | closed |
| T-01-SC | Tampering | packages | low | accept | No install (plan 01-05) | closed |
| T-01-15 | Tampering | invariant pages | medium | mitigate | Each claim cites SPEC, DECISIONS or @v1.0.2 code; the lint checks the citation exists at the tag (plan 01-06) | closed |
| T-01-16 | Information disclosure | wiki content | low | accept | Public repository docs; no personal or machine data written (plan 01-06) | closed |
| T-01-SC | Tampering | packages | low | accept | No install (plan 01-06) | closed |
| T-01-17 | Tampering | hostile-names.zip | high | mitigate | Harness never extracts (grep gate); only entry names read with ZipFile.OpenRead (plan 01-07) | closed |
| T-01-18 | Tampering | corpus bytes | medium | mitigate | SHA-256 manifest checked every run; `-text` and `binary` attributes committed before the corpus (ancestor check) (plan 01-07) | closed |
| T-01-SC | Tampering | packages | low | accept | FixtureGen adds no package (plan 01-07) | closed |
| T-01-19 | Repudiation | V1Driver.Paths rule table | medium | mitigate | Ordinal exact or anchored patterns with Sources; unknown text throws; reviewed again in plan 01-20 (plan 01-08) | closed |
| T-01-44 | Repudiation | returns merge (01-08, 01-17, 01-18, 01-21) | medium | mitigate | `check-returns-merged.ps1` in every merge task's verify fails on a missing, unknown or partly applied returns file; two mutation criteria prove it can fail; returns text is read as data only (plan 01-08) | closed |
| T-01-20 | Tampering | env var tests | low | mitigate | Restore variables in finally, as v1 did (plan 01-08) | closed |
| T-01-SC | Tampering | packages | low | accept | No install (plan 01-08) | closed |
| T-01-21 | Tampering | catalog save | high | mitigate | Ported tests assert a malformed file is byte-identical after load and a changed-on-disk file is not overwritten (plan 01-09) | closed |
| T-01-22 | Repudiation | CatalogRules | medium | mitigate | Unknown problem text throws UnmappedV1MessageException; reviewed in plan 01-20 (plan 01-09) | closed |
| T-01-SC | Tampering | packages | low | accept | No install (plan 01-09) | closed |
| T-01-23 | Repudiation | BackupRules | medium | mitigate | Structured fields first; unknown failure text throws; plan 01-20 reviews the table (plan 01-10) | closed |
| T-01-24 | Tampering | link layouts | medium | mitigate | Generators write only under TempRoot; cleanup never follows links (plan 01-03) (plan 01-10) | closed |
| T-01-SC | Tampering | packages | low | accept | No install (plan 01-10) | closed |
| T-01-25 | Information disclosure | scan tests | low | mitigate | Templates point into TempRoot only; no real profile folder is read (plan 01-11) | closed |
| T-01-SC | Tampering | packages | low | accept | No install (plan 01-11) | closed |
| T-01-26 | Repudiation | feature inventory | medium | mitigate | Each row cites its v1 source at the tag; lint resolves every Behaviour page link; plan 01-21 human sign-off (plan 01-12) | closed |
| T-01-SC | Tampering | packages | low | accept | No install (plan 01-12) | closed |
| T-01-28 | Tampering | OD1 tests | high | mitigate | v2 expectation asserts no archive written and existing archives byte-identical; skipped on V1 only through the Decision trait and the gate (plan 01-13) | closed |
| T-01-29 | Denial of service | free-space tests | low | mitigate | Unmounted drive and UNC probes only query; acceptance criterion asserts nothing is created (plan 01-13) | closed |
| T-01-SC | Tampering | packages | low | accept | No install (plan 01-13) | closed |
| T-01-30 | Tampering | restore order | high | mitigate | Ported failure-point tests assert observable state after each injected failure; prohibition forbids reordering (plan 01-14) | closed |
| T-01-31 | Repudiation | Declined versus no-op | high | mitigate | PromptRecord list plus OutcomeKind.Declined; KNOW-03 truth asserted (plan 01-14) | closed |
| T-01-32 | Tampering | junction restore test | medium | mitigate | LinkedSaveFolder under TempRoot only; cleanup never follows the link (plan 01-14) | closed |
| T-01-SC | Tampering | packages | low | accept | No install (plan 01-14) | closed |
| T-01-27 | Repudiation | enum conversions | medium | mitigate | Switch expressions throw on unknown values, so a new v1 kind cannot map silently (plan 01-15) | closed |
| T-01-SC | Tampering | packages | low | accept | No install (plan 01-15) | closed |
| T-01-33 | Repudiation | unmapped rows | medium | mitigate | Class.* counts checked against the inventory by the lint; engine-pinning tests reported instead of listed (plan 01-16) | closed |
| T-01-SC | Tampering | packages | low | accept | No install (plan 01-16) | closed |
| T-01-35 | Repudiation | merge | medium | mitigate | Missing page or ID stops the merge; `check-returns-merged.ps1 -Merger 01-17` fails on any missing returns file or unapplied line; strict lint after the merge (plan 01-17) | closed |
| T-01-SC | Tampering | packages | low | accept | No install (plan 01-17) | closed |
| T-01-36 | Repudiation | UI script coverage | medium | mitigate | Lint FI coverage rule under -ExitGate on; human sign-off in plan 01-21 (plan 01-18) | closed |
| T-01-SC | Tampering | packages | low | accept | No install (plan 01-18) | closed |
| T-01-37 | Information disclosure | cases and pitfalls | medium | mitigate | Write only technical content; no machine names, user names, local paths beyond repo-relative ones, or personal data from planning notes (plan 01-19) | closed |
| T-01-38 | Repudiation | ledger | low | mitigate | Row count checked against git log at the tag (plan 01-19) | closed |
| T-01-SC | Tampering | packages | low | accept | No install (plan 01-19) | closed |
| T-01-39 | Tampering | hostile-names restore | high | mitigate | Runs only through the driver into a TempRoot save folder; tests assert nothing outside save and backup folders changes and no reserved, drive-relative, parent-relative or stream entry is created (plan 01-20) | closed |
| T-01-40 | Repudiation | rule tables | high | mitigate | Every v1 message site reviewed and recorded; grep gate forbids case-insensitive or substring matching (plan 01-20) | closed |
| T-01-SC | Tampering | packages | low | accept | No install (plan 01-20) | closed |
| T-01-41 | Repudiation | exit gate | high | mitigate | Full suite, skip gate with zero allowance and exit-gate lint must pass in one command; allowance change forbidden (plan 01-21) | closed |
| T-01-42 | Tampering | tag v1.0.2 | high | mitigate | Hash compared before and after; numstat shows only the IVT line (plan 01-21) | closed |
| T-01-43 | Information disclosure | CI diagnostics | low | accept | `whoami /groups` on a hosted runner shows runner groups only (plan 01-21) | closed |
| T-01-SC | Tampering | packages | low | accept | No install (plan 01-21) | closed |
| T-01-02 | Tampering | scripts/lint-wiki.ps1 | medium | mitigate | Wiki text is parsed with regex only; no Invoke-Expression, no dot-sourcing of docs (moved here from plan 01-01 with the lint) (plan 01-22) | closed |
| T-01-SC | Tampering | packages | low | accept | No install (plan 01-22) | closed |
| T-01-01 | Elevation | .github/workflows/*.yml | high | mitigate | No `${{ }}` in `run:`; `permissions: contents: read`; actions pinned by SHA (acceptance criteria grep `run:` lines and removed pins); moved here from plan 01-01 with the CI task (plan 01-23) | closed |
| T-01-SC | Tampering | packages | low | accept | No install (plan 01-23) | closed |
| T-01-34 | Tampering | sources pages | low | mitigate | Only URLs already verified in RESEARCH.md; summaries, not copies (moved here from plan 01-17 with the source pages) (plan 01-24) | closed |
| T-01-SC | Tampering | packages | low | accept | No install (plan 01-24) | closed |

*Status: open · closed · open — below high threshold (non-blocking)*
*Severity: critical > high > medium > low — only open threats at or above workflow.security_block_on count toward threats_open*
*Disposition: mitigate (implementation required) · accept (documented risk) · transfer (third-party)*

Several plans reuse the ID `T-01-SC` (supply chain) for their own row; each row names its plan.

### Evidence for the high-severity mitigations (2026-12-09)

- **T-01-01** workflows: no `${{ }}` in any `run:` line (expressions only in `concurrency`, the cache key and `if`); `permissions: contents: read` in `test.yml` and `wiki-lint.yml`; every `uses:` pinned by a 40-character SHA.
- **T-01-02 / T-01-09** scripts: `Invoke-Expression`, `iex` and scriptblock creation occur 0 times in `lint-wiki.ps1` and `check-test-skips.ps1`; TRX is read with `DtdProcessing = Prohibit`.
- **T-01-04 / T-01-40** `V1MessageMap`: anchored, case-sensitive patterns; no `IgnoreCase`, `Contains` or `StartsWith`; `V1MessageMapTests` 9/9 green; WR-15 made unknown backup-root text fail closed as well.
- **T-01-06** `TempRoot`: the containment check throws outside the root; `Dispose_unlinks_a_junction_and_leaves_a_target_outside_the_root_untouched` is green; WR-10 and WR-11 tightened link and sweep handling.
- **T-01-12 / T-01-41** skip gate: 13 bad fixtures (zero results, failed result, unknown and case-variant prefixes, unknown decision, over-allowance, below the V1 minimum, untagged decision, unknown platform capability, among others) fail; script self-tests 53/53; full run 1209 results, 0 failed, allowance empty.
- **T-01-17 / T-01-39** hostile archive: `ExtractToDirectory|ExtractToFile` occur 0 times in the integrity tests; robustness tests restore only through the driver into a TempRoot.
- **T-01-21 / T-01-28 / T-01-30 / T-01-31** behaviour tests green on V1Driver (347 passed, 25 skipped with `decision:` or `platform:` reasons).
- **T-01-42** tag `v1.0.2` at `2eebb47`; `git diff --numstat v1.0.2 -- src tests/SavegameBunker.Tests` lists only the IVT line.
- **T-01-SC** (high, plan 01-01): test packages pinned exactly (`xunit.v3.mtp-off 4.0.4`, `xunit.runner.visualstudio 4.0.2`, `Microsoft.NET.Test.Sdk 18.12.0`); no shipping package added.

---

## Accepted Risks Log

| Risk ID | Threat Ref | Rationale | Accepted By | Date |
|---------|------------|-----------|-------------|------|
| AR-01-01 | T-01-03 (plan 01-01) | Only SavegameBunker.Acceptance.V1 gains access; the assembly is never shipped | planner, confirmed at phase close | 2026-12-09 |
| AR-01-02 | T-01-SC (plan 01-02) | No package added in this plan | planner, confirmed at phase close | 2026-12-09 |
| AR-01-03 | T-01-SC (plan 01-03) | No package added | planner, confirmed at phase close | 2026-12-09 |
| AR-01-04 | T-01-SC (plan 01-04) | No package install | planner, confirmed at phase close | 2026-12-09 |
| AR-01-05 | T-01-SC (plan 01-05) | No install | planner, confirmed at phase close | 2026-12-09 |
| AR-01-06 | T-01-16 (plan 01-06) | Public repository docs; no personal or machine data written | planner, confirmed at phase close | 2026-12-09 |
| AR-01-07 | T-01-SC (plan 01-06) | No install | planner, confirmed at phase close | 2026-12-09 |
| AR-01-08 | T-01-SC (plan 01-07) | FixtureGen adds no package | planner, confirmed at phase close | 2026-12-09 |
| AR-01-09 | T-01-SC (plan 01-08) | No install | planner, confirmed at phase close | 2026-12-09 |
| AR-01-10 | T-01-SC (plan 01-09) | No install | planner, confirmed at phase close | 2026-12-09 |
| AR-01-11 | T-01-SC (plan 01-10) | No install | planner, confirmed at phase close | 2026-12-09 |
| AR-01-12 | T-01-SC (plan 01-11) | No install | planner, confirmed at phase close | 2026-12-09 |
| AR-01-13 | T-01-SC (plan 01-12) | No install | planner, confirmed at phase close | 2026-12-09 |
| AR-01-14 | T-01-SC (plan 01-13) | No install | planner, confirmed at phase close | 2026-12-09 |
| AR-01-15 | T-01-SC (plan 01-14) | No install | planner, confirmed at phase close | 2026-12-09 |
| AR-01-16 | T-01-SC (plan 01-15) | No install | planner, confirmed at phase close | 2026-12-09 |
| AR-01-17 | T-01-SC (plan 01-16) | No install | planner, confirmed at phase close | 2026-12-09 |
| AR-01-18 | T-01-SC (plan 01-17) | No install | planner, confirmed at phase close | 2026-12-09 |
| AR-01-19 | T-01-SC (plan 01-18) | No install | planner, confirmed at phase close | 2026-12-09 |
| AR-01-20 | T-01-SC (plan 01-19) | No install | planner, confirmed at phase close | 2026-12-09 |
| AR-01-21 | T-01-SC (plan 01-20) | No install | planner, confirmed at phase close | 2026-12-09 |
| AR-01-22 | T-01-43 (plan 01-21) | `whoami /groups` on a hosted runner shows runner groups only | planner, confirmed at phase close | 2026-12-09 |
| AR-01-23 | T-01-SC (plan 01-21) | No install | planner, confirmed at phase close | 2026-12-09 |
| AR-01-24 | T-01-SC (plan 01-22) | No install | planner, confirmed at phase close | 2026-12-09 |
| AR-01-25 | T-01-SC (plan 01-23) | No install | planner, confirmed at phase close | 2026-12-09 |
| AR-01-26 | T-01-SC (plan 01-24) | No install | planner, confirmed at phase close | 2026-12-09 |

*Accepted risks do not resurface in future audit runs.*

---

## Security Audit Trail

| Audit Date | Threats Total | Closed | Open | Run By |
|------------|---------------|--------|------|--------|
| 2026-12-09 | 68 | 68 | 0 | orchestrator (/gsd-secure-phase 01, L1 grep depth) |

---

## Sign-Off

- [x] All threats have a disposition (mitigate / accept / transfer)
- [x] Accepted risks documented in Accepted Risks Log
- [x] `threats_open: 0` confirmed
- [x] `status: verified` set in frontmatter

**Approval:** verified 2026-12-09
