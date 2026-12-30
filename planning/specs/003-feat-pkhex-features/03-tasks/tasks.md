# Tasks: 003-feat-pkhex-features

- **Built from plan version:** 1.0

C# paths are under `core/PkhexBridge/`, Kotlin paths under `shared/src/commonMain/kotlin/app/pkhexnative/`. In every task the failing test is written first, in `core/PkhexBridge.Tests/` or `shared/src/*Test/`. Each phase ends with `mise run test`, `mise run test-android` and a progress entry.

## Phase 0: Foundation
- [x] T001 (FR-001) Write Kotlin tests that run a batch edit and list Black 2's blocks in the compiled library; confirm they fail; keep PKHeX.Core whole in `PkhexBridge.csproj`.
- [x] T002 (FR-001, NFR-003) Add `Dispatcher.cs`, `Session.cs` and `Blobs.cs`; move opening, boxes and closing onto them; remove `Bridge.cs` and `Models.cs`.
- [x] T003 (FR-001, FR-017) Switch `Exports.cs`, `pkhex_bridge.h`, JNA and iOS bindings to the new C interface; add the typed client in `core/`.
- [x] T004 (FR-017, NFR-004) Split `App.kt` into `ui/` and `features/`, with navigation for wide and narrow windows.
- [ ] T005 (FR-017) Run a core test in the iOS simulator from `.github/workflows/build.yml`; fix what the first run finds. Needs the user to push the repository.

## Phase 1: Safe saving (US-001)
- [x] T006 (FR-002) Export a save in `Session.cs`, with tests that an unedited export keeps all data.
- [ ] T007 (FR-002) Export through the file picker on every platform; overwrite with confirmation and backup on desktop (`Platform*.kt`, `features/save/`). *Open: works on desktop and Android; iOS is not compiled yet (T005).*
- [x] T008 (FR-004) Track unsaved changes; ask before opening another save or closing (`features/save/`, `desktopApp/`).
- [ ] T009 (FR-004) Keep and offer a recovery copy on Android and iOS (`Platform*.kt`). *Open: works on Android; iOS is not compiled yet (T005).*
- [x] T010 (FR-003) Undo and redo in `History.cs`, with exact data comparison in tests.
- [x] T011 (FR-005) Memory cards, files with several saves, choosing the type when unclear, and finding saves in a folder on desktop.
- [x] T012 (FR-002) Checksum check, and an explanation when a save cannot be exported.

## Phase 2: Pokémon editor (US-002)
- [x] T013 (FR-006) Editor state in `Pokemon/`: load, set, store, with each format's fields and limits; tests over PK1 to PA9.
- [x] T014 (FR-006) `list.*` methods filtered for the open save.
- [x] T015 (FR-006) Field controls in `ui/`: searchable choice, number, text, toggle, date.
- [x] T016 (FR-006) Main and Met tabs.
- [x] T017 (FR-006) Stats tab: IVs, EVs, AVs, GVs, EXP, nature, Hidden Power, Tera and Dynamax.
- [x] T018 (FR-006) Moves tab: moves, PP, relearn moves, legal moves marked.
- [x] T019 (FR-006) Cosmetic and OT/Misc tabs.
- [x] T020 (FR-007) Legality panel with details and one-tap suggestions; compare with PKHeX's test files (`mise run test-data`).
- [x] T021 (FR-006) Ribbons and memories.
- [x] T022 (FR-006) Technical records, move shop, plus records, Super Training.
- [x] T023 (FR-006) Special text, form arguments, contest stats, shiny leaves, catch rate, size and CP, status.

## Phase 3: Boxes and party (US-003)
- [x] T024 (FR-008) `Slots/`: move, swap, copy, delete, locked slots, through `History.cs`; one undo step each. *Delete was done in phase 1.*
- [x] T025 (FR-008) Box and party screens: six columns on phones, editor beside boxes on wide windows.
- [x] T026 (FR-008, FR-017) Drag and drop on desktop; long press and action sheet on touch.
- [x] T027 (FR-008) Daycare, other slots, Stadium teams, all-boxes view. *Editing daycare details moved to phase 5.*
- [x] T028 (FR-008) Sort, clear and modify menus; box names, order and wallpapers.
- [x] T029 (FR-016) `mise run sprites`, `SpriteName.cs`, and sprites for Pokémon, items, balls and types, with text when absent.
- [x] T030 (FR-008) Preview on hover or long press.

## Phase 4: Import and export (US-004)
- [x] T031 (FR-009) Pokémon files: import with conversion between generations, export; tests over every format.
- [x] T032 (FR-009) Load and dump boxes with naming options; binary box data.
- [x] T033 (FR-009) Mystery Gift files to Pokémon; battle video teams; GO Park entities.
- [x] T034 (FR-010) Showdown sets, party, box; team links after confirmation.
- [x] T035 (FR-011) Make QR codes, and read them from an image on the device.
- [x] T036 (FR-009, FR-017) Dropping files on the desktop window; opening files from other apps on mobile.

## Phase 5: Save editor basics (US-005)
- [x] T037 (FR-012) Form model, registry and PKHeX labels in `Forms/`; test the registry against `SAVEditor.cs:1326-1371` for every save type.
- [x] T038 (FR-012) Form renderer in `features/forms/`, for wide and narrow windows.
- [x] T039 (FR-012) Port simple trainer info, items and simple Pokédex; adjust the model, then freeze it.
- [x] T040 (FR-012) Event flags and constants, with search and comparing two saves.
- [x] T041 (FR-012) Mystery Gifts in the save, gift ribbons.
- [x] T042 (FR-012) Mailbox, chatter, daycare details (seed, egg; from T027).
- [x] T043 (FR-012) Block data editor, with import and export of blocks.

## Phase 6: Gen 1-3 editors (US-006)
- [x] T044 [P] (FR-013) Gen 1 and 2: event reset, Hall of Fame, Crystal misc, clock reset.
- [x] T045 [P] (FR-013) Gen 3: misc, clock, roamer, Hall of Fame.
- [x] T046 [P] (FR-013) Gen 3: Secret Base, Pokéblock case, Box RS wallpaper export.

## Phase 7: Gen 4-5 editors (US-006)
- [x] T047 [P] (FR-013) Gen 4: Pokédex, misc, Poffin case, Pokégear, Korean conversion.
- [x] T048 [P] (FR-013) Diamond, Pearl and Platinum: Underground, honey trees. HeartGold and SoulSilver: Apricorns, Safari Zone.
- [x] T049 [P] (FR-013) Pokéathlon, Geonet, DLC.
- [x] T050 [P] (FR-013) Battle Revolution: trainer, gear, battle passes.
- [x] T051 [P] (FR-013) Gen 5: Pokédex, misc, DLC, C-Gear skin.
- [x] T052 [P] (FR-013) Gen 5: Medals, Join Avenue, Global Link, Unity Tower.

## Phase 8: Gen 6-7 editors (US-006)
- [ ] T053 [P] (FR-013) Gen 6: trainer, both Pokédexes, Hall of Fame, box layout, Link.
- [ ] T054 [P] (FR-013) Gen 6: Poké Puffs, Pokéblocks, O-Powers, Super Training, Secret Base, berry field, roamer, Friend Safari, photo and passer-by export.
- [ ] T055 [P] (FR-013) Gen 7: trainer, Pokédex, Poké Beans, Zygarde cells, Festival Plaza, Hall of Fame.
- [ ] T056 [P] (FR-013) Let's Go: trainer, Pokédex, capture records, event work.

## Phase 9: Gen 8-9 editors (US-006)
- [ ] T057 [P] (FR-013) Sword and Shield: trainer, Pokédex, raids.
- [ ] T058 [P] (FR-013) Brilliant Diamond and Shining Pearl: trainer, Pokédex, flags, misc, Poffins, Seals, Underground.
- [ ] T059 [P] (FR-013) Legends: Arceus: trainer, Pokédex with research tasks.
- [ ] T060 [P] (FR-013) Scarlet and Violet: trainer, both Pokédexes, raids, seven-star raids, fashion.
- [ ] T061 [P] (FR-013) Legends: Z-A: trainer, Pokédex, flags, fashion, donuts.

## Phase 10: Search and bulk editing (US-007)
- [ ] T062 (FR-014) Encounter search in `Search/`, with cancelling and results in pages.
- [ ] T063 (FR-014) Mystery Gift database and Pokémon database over saves and folders.
- [ ] T064 (FR-014) Search screens; send a result to the editor.
- [ ] T065 (FR-015) Batch editor in `Batch/`: preview, run, one undo step, instruction builder.
- [ ] T066 (FR-014) Box report with sorting and CSV export; stat chart.

## Phase 11: Languages and settings (US-008)
- [ ] T067 (FR-016) Switch language for names and labels; add the app's own labels in the same 10 languages.
- [ ] T068 (FR-016) Settings screen and storage: theme, sprite style, backups, legality and import options.
- [ ] T069 (FR-016, FR-017) Keyboard shortcuts on desktop; about and credits.

## Phase 12: Final check
- [ ] T070 (FR-013) Compare every inventory row with PKHeX and record the result; `mise run parity` on real saves.
- [ ] T071 (NFR-001, NFR-002, NFR-004) Measure speed; check that nothing connects unasked; check screen reader names.
- [ ] T072 (FR-017) Run all five platforms in the workflow and the main path on each.
- [ ] T073 (—) Update the README; run all tests and builds; complete `04-implement/verification.md`.

## Dependencies
- Phase 0 blocks everything. T005 waits for the user to push to GitHub; phases 1 to 4 may continue meanwhile.
- Phase 1 comes before any editing. Phase 2 comes before 3 and 4.
- T037 to T039 block T040 to T061 (T044 to T061 can run in any order).
- T013 blocks T064. T010 blocks T065.
- T070 needs at least one real save per game the user cares about.
