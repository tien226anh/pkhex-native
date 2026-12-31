# Verification: 004-feat-ui-redesign

- **Verified against:** spec version 1.0, plan version 1.1

<!-- One row per requirement and acceptance criterion in the spec. The item
is done only when every row passes with evidence. -->

| Requirement | Check | Evidence (test name, command output, path:line) | Pass |
|---|---|---|---|
| AC-001, AC-002, FR-002 | Slots show picture and level, signs for illegal and shiny, quiet empty slots | Screenshots `look-*-boxes.png`, compared with the mockup | [x] |
| AC-003, FR-003 | All actions without scrolling, problems one tap away | `LayoutTest.aLongPressShowsAllActionsWithoutScrolling`; emulator at 320x640 | [x] |
| AC-004 | Sort and Import beside the name of the box | `LayoutTest.aWideWindowShowsSortingAndImporting` | [x] |
| AC-005 | Top with picture, name, level, types and legality | `LookTests.Every_format_tells_picture_and_types`, `Problems_are_counted_and_gender_is_told`; `AppContentTest` taps the sign for problems; `look-*-main.png` | [x] |
| AC-006 | Main facts without scrolling at 390x760 | `LayoutTest.aPhoneShowsTheMainFactsOfAPokemonAtOnce` | [x] |
| AC-007 | Bars, effect of the nature, limit of EVs | `LookTests.Stats_have_a_scale_and_show_what_the_nature_does`, `Totals_are_known_right_after_storing`; `look-*-stats.png` | [x] |
| AC-008 | Type of each move | `LookTests.Moves_items_and_balls_have_pictures`; `legality.png` | [x] |
| AC-009 | Save button always visible | `LayoutTest.whatMattersFitsWithLargeTextOnASmallPhone` | [x] |
| AC-010, FR-005 | Export from both areas | `LayoutTest.exportIsAlwaysInReach` | [x] |
| AC-011, FR-006 | Groups, icons, explanations, search | `LookTests.Every_editor_is_explained_and_grouped`, `ThemeTest.everyEditorHasAnIcon`, `LayoutTest.editorsAreExplainedAndFound` | [x] |
| AC-012, FR-007 | Shared lines, choices, menus | `LayoutTest.shortFieldsShareALine`; screenshots of the editors | [x] |
| AC-013 | Minus and plus | `LayoutTest.itemsAreCountedWithButtons` | [x] |
| FR-001 | Own theme, light and dark | `look-*-light-*.png`, `look-*-dark-*.png` | [x] |
| FR-004 | See AC-005 to AC-009 | | [x] |
| FR-008 | Start screen, dialogs and lists | `ExchangeScreenTest`, `AppContentTest`; their screenshots | [x] |
| NFR-001 | Contrast | `ThemeTest.textAndSignsCanBeReadInBothThemes` | [x] |
| NFR-002, NFR-003 | Sizes, names, nothing cut off | `LayoutTest.everyScreenInBothThemes`, `LayoutTest.everyEditorFits` | [x] |
| NFR-004 | No feature lost | Texts of all actions compared with `main`; all UI tests of before pass, with changed labels where the design changed them | [x] |

## Global checks
- [x] Full test suite passes: `mise run test`, 1145 C# and 101 Kotlin tests; `mise run test-android`
- [x] Linter and build pass: `mise run build-desktop` and `build-android`; the desktop app starts; walked through by hand on the emulator. There is no linter. iOS is not built yet: that needs the workflow on GitHub
- [x] Nothing outside the planned files was changed, or the change is logged in progress.md
- [x] Docs updated where the change affects them
