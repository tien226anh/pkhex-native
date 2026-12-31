# Verification: 004-feat-ui-redesign

- **Verified against:** spec version 2.0, plan version 2.0. The check of version 1 is in the git history of this file.

<!-- One row per requirement and acceptance criterion in the spec. The item
is done only when every row passes with evidence. -->

| Requirement | Check | Evidence (test name, command output, path:line) | Pass |
|---|---|---|---|
| AC-101, FR-101 | One page with everything; what a game lacks is left out | `PokemonCardTest.everythingIsOnOnePage`, `CardTests` | [x] |
| AC-102 | No scrolling at 1240x760, down to the last stat at 390x760 | `PokemonCardTest.everythingIsOnOnePage` (with a problem and its button, which need the most room), `aPhoneShowsItDownToTheLastStat` | [x] |
| AC-103 | Values are changed where they are | `PokemonCardTest.valuesAreChangedWhereTheyAre` | [x] |
| AC-104 | Sliders, limit of the EVs, typing beyond it | `PokemonCardTest.aSliderChangesAStatWhileItMoves`, `SaveSafetyTest.draggingOnlyStoresTheLastPosition` | [x] |
| AC-105 | First problem with its solution | `PokemonCardTest.aProblemComesWithWhatSolvesIt` | [x] |
| AC-106 | Sections fold open one at a time and have a summary | `PokemonCardTest.sectionsFoldOpenOneAtATime` | [x] |
| AC-107 | Arrows and swipe | `PokemonCardTest.arrowsAndSwipesLeadToTheNextPokemon`, `SaveSafetyTest.theNextPokemonIsTheOneInTheNextUsedSlot` | [x] |
| AC-108, AC-109, FR-107 | Party above or below, also after a restart | `AppContentTest.thePlaceOfThePartyIsRemembered` | [x] |
| AC-110, FR-102 | Tabs, any box in at most three taps | `BoxScreenTest.boxesAreTabs`, `anyBoxIsNear` | [x] |
| AC-111, AC-112, FR-103 | Actions below the card, choosing the new slot, dragging | `PokemonCardTest.copyingFromTheCardAsksForTheSlot`, `BoxScreenTest` (dragging, `aLongPressMovesAcrossBoxes`, `movingCanBeCancelled`) | [x] |
| AC-113 | Empty slot | `PokemonCardTest.anEmptySlotOffersThreeWaysToFillIt`, `ExchangeScreenTest.aSetFillsAnEmptySlot` | [x] |
| AC-114 | Messages with Undo | `PokemonCardTest.copyingFromTheCardAsksForTheSlot`, `BoxStateTest.deletingLeavesAnEmptySlotOnTheCard`, `AppContentTest.aNoticeGoesAwayByItself` | [x] |
| AC-115, FR-104 | List on the left | `AppContentTest.aWideWindowHasTheListTheBoxAndThePokemon` | [x] |
| AC-116 | Bar on a phone | `AppContentTest.aPhoneShowsOneThingAtATime`, `aSaveWithoutBagHasNoItemsInTheBar` | [x] |
| AC-117, FR-105 | Values as lines, changed in place, search | `SaveEditorScreenTest.itemsAreAddedAndCounted`, `longListsHaveASearch`; screenshots | [x] |
| AC-118 | An item stays at count 0 | `SaveEditorScreenTest.itemsAreAddedAndCounted`, `StoringTests.An_item_stays_on_the_page_when_its_count_reaches_0` | [x] |
| AC-119 | This file | `AppContentTest.aWideWindowHasTheListTheBoxAndThePokemon`; `look-*-file.png` | [x] |
| AC-120, AC-121, FR-106 | Stored at once, undone one by one | `SaveEditorScreenTest.everyValueIsAStepOfItsOwn`, `leavingAnEditorKeepsWhatWasTyped`, `StoringTests` | [x] |
| AC-122 | A refused value says why at the field | `PokemonCardTest.aRefusedValueSaysWhyAtTheField`, `SaveSafetyTest.aRefusedValueStaysInTheFieldAndIsNotStored` | [x] |
| AC-123 | Not exported yet, and asking first | `AppContentTest.changesAreExportedAndAreNotLostWithoutAsking` | [x] |
| AC-124, AC-125 | Counters, Pokédex and original trainer | `StoringTests` | [x] |
| FR-108 | Size of the window | `Main.kt` opens at 1240x800 | [x] |
| NFR-001 | Contrast | `ThemeTest.textAndSignsCanBeReadInBothThemes` | [x] |
| NFR-002, NFR-003 | Sizes, names, nothing cut off | `LayoutTest.everyScreenInBothThemes` (four sizes, both themes, 130 %), `everyEditorFits` (every sample save) | [x] |
| NFR-004 | No feature lost | Ids of all fields and actions compared with version 1: none is missing | [x] |
| NFR-005 | 20 steps for saves up to 4.5 MB | `StoringTests` | [x] |
| NFR-006 | Within 100 ms | `StoringTests.Changes_are_fast_enough`: at most 25 ms (Scarlet and Violet) in the core on a Mac. Phones were not measured | [x] |
| NFR-007 | Missing and damaged settings | `SaveSafetyTest.settingsAreKept` | [x] |

## Global checks
- [x] Full test suite passes: `mise run test`, 1381 C# and 110 Kotlin tests; `mise run test-android`
- [x] Build passes: `mise run build-desktop` and `build-android`. There is no linter
- [x] By hand on the emulator (320x640): new Pokémon, slider, copying, sections, party below after a restart, More, back button
- [x] The packaged desktop app starts. Its screens and dragging with the mouse were only checked by tests, not by hand
- [ ] iOS: needs the workflow on GitHub, which the user starts
- [ ] A real save file, by the user
- [x] Nothing outside the planned files was changed, or the change is logged in progress.md
- [x] Docs updated where the change affects them
