# Tasks: 004-feat-ui-redesign

- **Built from plan version:** 1.1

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
