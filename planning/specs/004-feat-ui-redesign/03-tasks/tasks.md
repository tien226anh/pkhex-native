# Tasks: 004-feat-ui-redesign

- **Built from plan version:** 2.0 (T001 to T015: 1.1)

Each task starts with its tests and ends with screenshots in both themes.

## Phase 1: Foundation
- [x] T001 (FR-001, NFR-001) Contrast test, then theme with colours, shapes and type in `ui/Theme.kt`, and `ui/TypeColors.kt`.
- [x] T002 (FR-003, FR-006) Icons in `ui/Icons.kt`.
- [x] T003 (FR-008) Panel, tag, bar, action row with menu and search field in `ui/Parts.kt`.
- [x] T004 (FR-003, FR-004, FR-006) New properties of the bridge in C# and Kotlin, with C# tests.

## Phase 2: Pokémon
- [x] T005 (FR-005) Top bar with Export, and the two areas, in `ui/Navigation.kt` and `App.kt`.
- [x] T006 (FR-002) Panels and slots in `features/boxes/`.
- [x] T007 (FR-003) Sheet, menu, preview and box tools in `features/boxes/`.
- [x] T008 (FR-004) Top, tabs and bottom bar of the editor in `features/pokemon/`.
- [x] T009 (FR-004) Stats and moves pages, with bars and types drawn by `ui/Form.kt`.

## Phase 3: Save data and forms
- [x] T010 (FR-007) Fields and shared lines in `ui/Fields.kt` and `ui/Form.kt`.
- [x] T011 (FR-007) Tables, minus and plus, actions in menus in `ui/Form.kt`.
- [x] T012 (FR-006) Save area with groups and search in `features/save/`.
- [x] T013 (FR-008) Editor frame, dialogs, import and export, start screen and found saves.

## Final phase: Verification
- [x] T014 (NFR-002, NFR-003, NFR-004) Screenshots of every page of the sample saves at three sizes and with large text; a check that every action of before can still be reached.
- [x] T015 (—) `mise run test`, `build-desktop`, `build-android`, `test-android`; by hand on the emulator and desktop; `verification.md`; README.

## Dependencies
- T001 to T003 block everything else. T004 blocks T007, T008, T009 and T012.
- T010 blocks T011. T008 and T009 look right only after T010.

# Version 2

T001 to T015 are done and stay in the app, except where a task below replaces them.

## Phase 4: Storing at once
- [x] T016 (FR-106, NFR-005, NFR-006, plan 2.0) Steps that can be replaced in `History.cs`; test that prints the time per change.
- [x] T017 (FR-106, AC-120 to AC-122, AC-124, AC-125, plan 2.0) `pokemon.*` stores each change, with the flags for records and Pokédex and the trainer; `preview`; importing into a slot.
- [x] T018 (FR-106, AC-118, plan 2.0) `form.*` stores each change and opens again after undo; bag and event flags.
- [x] T019 (FR-106, AC-121, AC-123, plan 2.0) Kotlin: the new answers, `EditorState`, `SaveEditorState` and `AppState` without unsaved edits; "Save to box" and "Apply" go.

## Phase 5: The card
- [x] T020 (FR-101, NFR-004, plan 2.0) `PokemonEditor.Card.cs`: card, summaries, first problem with its suggestion; number of Pokémon per box.
- [x] T021 (FR-101, AC-101 to AC-103, AC-105, plan 2.0) `PokemonCard.kt` with values to tap and the problem (replaces T008).
- [x] T022 (FR-101, AC-104, plan 2.0) Stats with sliders, and moves (replaces T009).
- [x] T023 (FR-101, AC-106, AC-107, plan 2.0) Folding sections; next and previous Pokémon.

## Phase 6: Navigation and boxes
- [x] T024 (FR-104, FR-108, AC-115, AC-116, AC-119, plan 2.0) Three layouts, list, bar, More, This file, size of the window (replaces T005 and T012).
- [x] T025 (FR-107, NFR-007, plan 2.0) `Settings.kt` on all platforms.
- [x] T026 (FR-102, AC-108 to AC-110, plan 2.0) Party above or below, tabs for the boxes, menu.
- [x] T027 (FR-103, AC-111 to AC-114, plan 2.0) Actions below the card, empty slot, messages with Undo.

## Phase 7: Forms
- [x] T028 (FR-105, AC-117, plan 2.0) Fields as lines, editors beside the list (replaces T010 and the editor frame of T013).

## Final phase: Verification of version 2
- [x] T029 (NFR-001 to NFR-004, plan 2.0) Screenshots of all screens at four sizes and with large text; every field and action of version 1 can still be reached.
- [x] T030 (all, plan 2.0) `mise run test`, `build-desktop`, `build-android`, `test-android`; by hand on the emulator and desktop; `verification.md` for spec 2.0; README.

## Dependencies of version 2
- T016 blocks T017 and T018; both block T019. T019 blocks everything after it.
- T020 blocks T021 to T023. T025 blocks T026. T021 blocks T027.
