---
type: pitfall
description: "Why a style based on a WPF control type fails at run time on a WPF-UI control"
last_verified: 2026-12-29
status: stable
applies_to: v2
sources:
  - docs/UI-SPEC.md
---

# WPF-UI style keys

## Trap

A style for a `ui:` control written against the WPF type it derives from, for example `ListViewItem`, compiles and
then fails when the window loads.

## Symptom

- `BasedOn="{StaticResource {x:Type ListViewItem}}"`: the resource cannot be found.
- `TargetType="ListViewItem"` with `BasedOn` of the WPF-UI style: `InvalidOperationException`, "can only be based on
  a Style with a target type that is the base type".

## Why it happens

WPF-UI registers its styles under its own types. The key of the list item style is the `ui:ListViewItem` type, not
the WPF one.

## What works

Use the `ui:` type for both: `TargetType="{x:Type ui:ListViewItem}"` with
`BasedOn="{StaticResource {x:Type ui:ListViewItem}}"`, as `Themes/Styles.xaml` does. The same holds for `ui:Button`
and `ui:InfoBar`.

## Rebuild checklist

- [ ] Every style of a `ui:` control names the `ui:` type in both places.
- [ ] A window test shows the window and asserts no binding errors, because a missing key or a wrong path does not
      fail a build ([Resource lookups that fail quietly](ui-silent-resource-failures.md)).
