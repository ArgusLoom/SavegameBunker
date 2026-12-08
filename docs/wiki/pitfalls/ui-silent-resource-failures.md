---
type: pitfall
description: "Why a missing DynamicResource key shows no error, and why a lazily loaded string dictionary breaks when first read from several worker threads"
last_verified: 2026-12-08
status: stable
applies_to: both
sources:
  - tests/SavegameBunker.Tests/ResourceKeyTests.cs@v1.0.2
  - tests/SavegameBunker.Tests/StringsTests.cs#L36-L90@v1.0.2
  - src/SavegameBunker/Services/Strings.cs#L30-L90@v1.0.2
  - .planning/RETROSPECTIVE.md@v1.0.2
  - 989cde3
verified_by:
  - BHV-UI-016
  - BHV-UI-017
---

# Resource lookups that fail quietly

## Trap

Trusting that a resource reference which compiles also resolves, and that a string dictionary loaded from XAML can be read from any thread.

## Symptom

- A `{DynamicResource Foo}` that resolves to nothing neither throws nor warns; the property keeps its default. `PaletteRedBrush` shipped referenced but never defined, so every error row rendered in the ordinary foreground and a failed row looked like a healthy one. A rename later collided with WPF-UI's own identically named keys and shadowed them app-wide (`989cde3`).
- The status sweep reads strings from four threads at once against a cold dictionary. A resource dictionary loaded from a `Source` URI holds deferred BAML and deserialises on first access, which is not thread-safe: the app produced both "No string is authored for key" for a key that exists and "Unexpected BAML record".

## Why it happens

`DynamicResource` is resolved at run time and treats a miss as "use the default". A live `ResourceDictionary` is a WPF object with deferred loading, so concurrent first reads race.

## What works

- Guard the keys the project owns with a test that scans the XAML for referenced keys and compares them with defined ones, and that every severity colour has its brush (`tests/SavegameBunker.Tests/ResourceKeyTests.cs@v1.0.2`); give owned keys an app prefix so they can never collide with a library's.
- Make an unknown text key throw with the key name instead of returning a blank, and copy every entry out of the dictionary once, up front, before any worker thread reads it (`src/SavegameBunker/Services/Strings.cs#L30-L90@v1.0.2`; `tests/SavegameBunker.Tests/StringsTests.cs#L36-L90@v1.0.2` reads every key from eight threads).
- Give every counted sentence its own singular, so "Loaded 1 games." and "1 minutes ago" cannot ship (`tests/SavegameBunker.Tests/StringsTests.cs@v1.0.2`).

## Rebuild checklist

- [ ] A build-time check fails on a referenced owned resource key that no dictionary defines.
- [ ] Text lookups fail loudly on an unknown key and are safe to call from any thread from the first call.

## Distilled from

- [UI behaviour of the main window](../behaviors/ui-main-window.md) (BHV-UI-016, BHV-UI-017: error and warning colours)
- Commit `989cde3`; `.planning/RETROSPECTIVE.md@v1.0.2`
