---
type: behavior
description: "What the v2 build enforces on its own: a registry call in any v2 project fails the build, proven by a failing fixture project"
last_verified: 2026-12-10
status: stable
applies_to: v2
sources:
  - .planning/REQUIREMENTS.md
  - .planning/MILESTONE-CONTEXT.md
  - docs/DECISIONS.md
---

# Build enforcement

v2 turns some rules into compile errors instead of review comments: BannedApiAnalyzers reads the ban
lists under `build/`, and RS0030 is an explicit error in every v2 project. A rule the build enforces needs
a different proof than a rule the app enforces, because no black-box test can show that a forbidden call
was never written. The proof is a small fixture project that contains the forbidden call, built in a
nested `dotnet build` that must fail with `error RS0030` at the documented line. The test holds the
behaviour; this page maps the ID to it and does not restate the assertions.

### BHV-BUILD-001 — A registry call in any v2 project fails the build
- **Test:** `ApiBanFixtureTests.A_registry_call_fails_the_build` (Core tests)
- **Why it matters:** [No registry, no install detection](../invariants/no-registry.md): the registry list is wired into every v2 project, tests included, so the promise that the app never reads the registry cannot be broken by a single stray call.
