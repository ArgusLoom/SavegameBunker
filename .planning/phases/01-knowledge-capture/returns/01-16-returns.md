# Returns of plan 01-16

## Index lines


## Log lines


## Unmapped rows

### CrashReportTests — set ingested

| `CrashReportTests.A_failure_with_an_empty_message_still_produces_a_readable_report` | 1 | duplicate: BHV-UI-057 (an empty message falls back to "No further detail was given.") | BHV-UI-057 |
| `CrashReportTests.A_null_failure_is_rejected_rather_than_reported` | 1 | impl-detail: argument guard of the pure report builder; no user-visible outcome | BHV-UI-057 |
| `CrashReportTests.A_wrapped_failure_reports_the_innermost_message_not_the_generic_wrapper` | 1 | duplicate: BHV-UI-057 (the innermost message, not the wrapper's) | BHV-UI-057 |
| `CrashReportTests.The_report_carries_the_failures_own_message` | 1 | duplicate: BHV-UI-057 (the failure's own message is shown) | BHV-UI-057 |
| `CrashReportTests.The_report_names_what_was_happening` | 1 | duplicate: BHV-UI-057 (the report names what the app was doing) | BHV-UI-057 |
| `CrashReportTests.The_report_never_dumps_a_stack_frame` | 1 | duplicate: BHV-UI-061 (no stack frame in the report) | BHV-UI-061 |
| `CrashReportTests.The_report_says_the_application_is_still_running` | 1 | duplicate: BHV-UI-057 (the report says SavegameBunker is still running) | BHV-UI-057 |
| `CrashReportTests.The_report_uses_no_implementation_vocabulary` | 1 | duplicate: BHV-UI-061 (no exception type name, "null" or "dispatcher" in the report) | BHV-UI-061 |

### DirectoryWalkTests — set ingested

| `DirectoryWalkTests.A_fault_that_is_not_a_filesystem_fault_still_propagates` | 1 | impl-detail: the guard swallows only filesystem faults and lets a programming error through; no driver-visible outcome | BHV-STATUS-024 |
| `DirectoryWalkTests.A_healthy_listing_passes_through_without_reporting_a_fault` | 1 | impl-detail: DirectoryWalk.GuardListing passes a healthy listing through; the observable effect is a fully readable folder with no skipped path | BHV-STATUS-029 |
| `DirectoryWalkTests.A_listing_that_fails_midway_yields_what_it_had_and_reports_the_fault_once` | 1 | impl-detail: DirectoryWalk.GuardListing, the MoveNext guard that ends one failing listing and reports it once; the observable effect is a skipped path next to the readable totals | BHV-STATUS-024 |

### DriveHintsTests — set ingested

| `DriveHintsTests.*` | 11 | leaf-copy | Phase 2 leaf copy (ARCH-07); [Destination is the user's choice](../invariants/destination-is-the-users-choice.md) |

### DropFolderTests — set ingested

| `DropFolderTests.A_file_is_rejected` | 1 | duplicate: BHV-UI-029 (a dropped file is refused) | BHV-UI-029 |
| `DropFolderTests.A_missing_path_is_rejected` | 1 | duplicate: BHV-UI-029 (a dropped path that does not exist is refused) | BHV-UI-029 |
| `DropFolderTests.A_null_array_is_rejected` | 1 | duplicate: BHV-UI-029 (a payload with no file list is refused) | BHV-UI-029 |
| `DropFolderTests.An_empty_array_is_rejected` | 1 | duplicate: BHV-UI-029 (an empty payload is refused) | BHV-UI-029 |
| `DropFolderTests.One_existing_directory_is_accepted` | 1 | duplicate: BHV-UI-029 (exactly one existing folder is accepted by a drop) | BHV-UI-029 |
| `DropFolderTests.Two_directories_are_rejected` | 1 | duplicate: BHV-UI-029 (several dropped items get the no-drop cursor) | BHV-UI-029 |

### ElapsedFormatTests — set ingested

| `ElapsedFormatTests.*` | 15 | leaf-copy | Phase 2 leaf copy (ARCH-07); BHV-UI-050 |

### HelpPathTests — set ingested

| `HelpPathTests.*` | 8 | leaf-copy | Phase 2 leaf copy (ARCH-07); BHV-UI-052 |

### KnownGamesCatalogTests — set ingested

| `KnownGamesCatalogTests.*` | 20 | leaf-copy | Phase 2 leaf copy (ARCH-07); BHV-UI-038, BHV-SCAN-001 |

### RelativeTimeConverterTests — set ingested

| `RelativeTimeConverterTests.*` | 9 | leaf-copy | Phase 2 leaf copy (ARCH-07); BHV-UI-018 |

### ResourceKeyTests — set ingested

| `ResourceKeyTests.*` | 2 | leaf-copy | Phase 2 leaf copy (ARCH-07); [Resource lookups that fail quietly](../pitfalls/ui-silent-resource-failures.md) |

### ShellOpenTests — set ingested

| `ShellOpenTests.A_blank_path_is_missing` | 1 | duplicate: BHV-UI-028 (a blank or null path counts as missing) | BHV-UI-028 |
| `ShellOpenTests.A_directory_is_safe_to_open` | 1 | duplicate: BHV-UI-028 (a folder may be opened) | BHV-UI-028 |
| `ShellOpenTests.A_json_file_is_safe_to_open` | 1 | duplicate: BHV-UI-028 (a .json file may be opened) | BHV-UI-028 |
| `ShellOpenTests.A_missing_path_is_missing_not_unsafe` | 1 | duplicate: BHV-UI-028 (a missing path reads "That path doesn't exist.", not the refusal) | BHV-UI-028 |
| `ShellOpenTests.Anything_that_is_not_json_is_refused` | 1 | duplicate: BHV-UI-028 (an allow-list of exactly .json; executables, scripts, shortcuts and .txt are refused) | BHV-UI-028 |

### StringsTests — set ingested

| `StringsTests.A_counted_sentence_has_both_a_singular_and_a_plural` | 1 | duplicate: BHV-UI-018 (singular and plural wording pairs: "1 minute ago", "Loaded 1 game.", "1 backup available" are quoted in BHV-UI-018, BHV-UI-025 and BHV-UI-048) | BHV-UI-018 |
| `StringsTests.A_known_key_returns_its_authored_sentence` | 1 | impl-detail: v1 string-table seam (Strings.Get over Themes/Strings.en.xaml); v2 chooses its own text mechanism; the authored sentences are quoted in the BHV-UI blocks | BHV-UI-033 |
| `StringsTests.An_unknown_key_throws_loudly_with_the_key_name_in_the_message` | 1 | impl-detail: v1 string-table seam fails loudly on an unknown key instead of showing a blank | [Resource lookups that fail quietly](../pitfalls/ui-silent-resource-failures.md) |
| `StringsTests.Concurrent_first_access_from_many_threads_resolves_every_key` | 1 | impl-detail: v1 string dictionary is materialised up front because a lazily loaded resource dictionary is not safe to read from worker threads | [Resource lookups that fail quietly](../pitfalls/ui-silent-resource-failures.md) |
| `StringsTests.Every_toolbar_access_label_is_its_clean_label_plus_one_underscore` | 1 | duplicate: BHV-UI-036 (Alt access keys, deferred 2026-12-07) | BHV-UI-036 |
| `StringsTests.Format_fills_a_composed_strings_placeholders` | 1 | impl-detail: v1 string-table seam, placeholder filling ("2 hours ago") | BHV-UI-018 |
| `StringsTests.Preload_is_idempotent_and_safe_to_call_more_than_once` | 1 | impl-detail: v1 Strings.Preload idempotence | [Resource lookups that fail quietly](../pitfalls/ui-silent-resource-failures.md) |
| `StringsTests.The_eight_toolbar_mnemonics_are_all_different_letters` | 1 | duplicate: BHV-UI-036 (Alt access keys, deferred 2026-12-07; no two buttons share a letter) | BHV-UI-036 |
| `StringsTests.The_singular_load_message_does_not_say_games` | 1 | duplicate: BHV-UI-025 ("Loaded 1 game.") | BHV-UI-025 |

### WikiUrlTests — set ingested

| `WikiUrlTests.*` | 4 | leaf-copy | Phase 2 leaf copy (ARCH-07); BHV-UI-043 |

## Invariant links
