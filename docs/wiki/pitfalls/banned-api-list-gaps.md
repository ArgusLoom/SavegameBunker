---
type: pitfall
description: "How a BannedApiAnalyzers list can ban nothing without saying so, and what the guards beside it cover"
last_verified: 2026-12-29
status: stable
applies_to: v2
sources:
  - docs/DECISIONS.md#build-and-dependencies
  - docs/wiki/behaviors/build-enforcement.md
---

# Ban lists that ban nothing

## Trap

A line in a `BannedSymbols*.txt` file looks like a rule. Several kinds of line, or file, enforce nothing and raise no
diagnostic.

## Symptom

Measured with BannedApiAnalyzers 5.6.0 on the .NET 10 SDK by building a violating fixture for each point:

| Case | Result |
|------|--------|
| `M:System.IO.Directory.Delete` with no parameter list | does not flag `Directory.Delete("a")`: every overload needs its full documentation id |
| An entry that resolves to nothing (typo, wrong parameter type) | ignored, no diagnostic. Only a duplicate is an error (RS0031) |
| A list file not named `BannedSymbols.txt` or `BannedSymbols.*.txt` | ignored as a whole |
| A new overload in a new SDK (`File.WriteAllBytes` gained a span overload) | the compiler binds to it and passes the old list |
| Banning an argument value (`ZipArchiveMode.Create`) | not possible; ban the method |
| Method groups, type bans, namespace bans, property bans | caught. A bare `using` directive is not flagged |
| Anything reached by reflection, P/Invoke or a child process | not caught |

## Why it happens

The analyzer matches documentation ids against the symbols a compilation uses. It does not report a list entry that
matched nothing, so a misspelled ban and a ban nobody violates look alike.

## What works

- One list shared by all projects plus one per project, in `build/`.
- A test that resolves every entry to a symbol, and a default-deny test: every public member of the file and ZIP
  types is either in `build/ReadOnlyApis.txt` or banned.
- Ban every way to get a writable stream, so a `ZipArchive` can only be written to a stream that the file seam
  handed out.
- Exempt one file through `.editorconfig`, and test that the exemptions equal an allowlist.
- Set `dotnet_diagnostic.RS0030.severity = error`, so the ban holds even without warnings as errors.
- A violating fixture project built by a nested `dotnet build` that must fail, plus a compliant control.

## Rebuild checklist

- [ ] Every ban names all overloads.
- [ ] The completeness test runs after an SDK update.
- [ ] A new exemption shows up in the allowlist test.
