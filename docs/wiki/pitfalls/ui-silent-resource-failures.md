---
type: pitfall
description: "Why a missing DynamicResource key shows no error, and why a lazily loaded string dictionary breaks when first read from several worker threads"
last_verified: 2026-12-23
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
  - BHV-UI-234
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

## v2 coverage

The v2 app (Phase 7) holds each line of the checklist above as follows. Dated 2026-12-18 unless a line says otherwise.

- Line 1, a build-time check fails on a referenced owned resource key that no dictionary defines: `ResourceKeyTests.Every_SavegameBunker_owned_palette_resource_referenced_in_XAML_is_also_defined` and `ResourceKeyTests.Both_severity_colours_have_a_brush_to_go_with_them`, and the owned keys carry the `SavegameBunker` prefix. The first test reads every XAML file of the App, so the dialogs of Phase 8 are in it (2026-12-23).
- Line 2, text lookups fail loudly on an unknown key and are safe from any thread from the first call: the strings are a compiled `.resx` class, so an unknown key is a compile error; `ResxCoverageTests.The_designer_exposes_exactly_the_resx_keys` and `MessagesTests.A_code_without_a_resx_text_throws_naming_the_code` hold the two lookups, and `UiPitfallTests.Every_string_read_from_eight_threads_at_once_gives_the_text_one_read_gives` (BHV-UI-234) reads every string from eight threads.
- The singular line of the page: `UiPitfallTests.Every_counted_sentence_has_a_singular_and_a_plural_that_differ` (BHV-UI-234) pairs every `_One` sentence with its plural and fails when the two are equal. The counted sentences of Find games (`Find_Found`, `Find_AddMany`, `Find_NothingBody`, `Find_TakenTitle`) are among them (2026-12-23).

## Distilled from

- [UI behaviour of the main window](../behaviors/ui-main-window.md) (BHV-UI-016, BHV-UI-017: error and warning colours)
- Commit `989cde3`; `.planning/RETROSPECTIVE.md@v1.0.2`
