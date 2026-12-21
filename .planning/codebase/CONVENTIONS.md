---
last_mapped_commit: a901839af973db327fd11d7a880b048a02631b8a
last_mapped_at: 2026-12-21
---
# Coding Conventions

**Analysis Date:** 2026-12-21. The rules that differ from defaults are in `CLAUDE.md`; this page adds
what the v2 code shows.

## Language and files

- Everything written to disk is English, whatever language the conversation is in.
- One type per file, named after it; file-scoped namespaces that mirror folders (`SavegameBunker.Core.Backup`).
- Classes are `sealed` unless there is a reason; records for values and outcomes.
- XML doc comments on public and internal types explain why and cite SPEC, requirement or decision IDs
  (`APP-08`, `OD13`, `BHV-UI-207`). Comments inside methods explain why, never what.
- Allman braces, four spaces, collection expressions (`[]`), `is not null`, target-typed `new`.
- Line endings are mixed in the working tree (some files CRLF, some LF); `.gitattributes` normalises on
  commit. Keep a file's existing ending when editing it.

## Errors and outcomes

- Engines never throw across their boundary for an expected failure. They return `Result<T>`, an
  `OperationError` (`ErrorCode` plus arguments and detail) or an outcome union with a `Match` method
  (`EnsureBackupResult`, `RestoreOutcome`, `RecoveryOutcome`).
- Catches are narrow: `IOException or UnauthorizedAccessException`, with `when` filters where one case
  means something else. A broad catch carries `#pragma warning disable CA1031` and a comment saying why.
- Cancellation goes through `Cancellable.RunAsync`, whose cleanup runs once in every case; restore checks
  the token only at stage boundaries.
- Cleanup never replaces the original error.

## App patterns

- Every command comes from `CommandGate` (`MakeStart`, `MakeWindowAction`, `MakeCancel`); typed parameters
  are taken as `object` and cast, because WPF can pass a placeholder.
- Every question is a `DialogRequest` through `IShellDialogs`; a flow never shows a window itself.
- Flows take their collaborators and small callbacks in the constructor and hold no reference back to the
  shell. No DI container.
- Observable properties use the partial-property form `[ObservableProperty] public partial T X { get; private set; }`.
- Sentences come only from `Strings.resx`, formatted with `CompositeFormat` and the current culture.

## Tests

- Test names are sentences in snake_case. Every test that pins a behaviour carries
  `[Trait("Behavior", "BHV-…")]`, and the ID has an entry in `docs/wiki/behaviors/`.
- A fix starts with a failing test, committed first as `test(<plan>): …, failing`, then `fix(<plan>): …`.
- Skips need a prefixed reason: `pending:`, `decision:` or `platform:` (checked by the skip gate).

## Commits

Conventional prefixes with the plan as scope: `feat(07-11)`, `fix(07-13)`, `test(07-13)`, `docs(07-14)`,
`refactor(app)`. Work lands on `dev/refactoring`; `main` gets it in Phase 9.

## Tooling freeze

From Phase 3 on, no new guard, lint, gate or test about tests unless a real slipped defect justifies it
(ROADMAP, Cross-Phase Rules).

---

*Convention analysis: 2026-12-21*
