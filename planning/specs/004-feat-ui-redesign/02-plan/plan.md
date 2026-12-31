# Plan: 004-feat-ui-redesign

- **Version:** 1.1
- **Based on spec version:** 1.0

## Approach
Option B. [mockup.html](mockup.html) shows the result; open it in a browser. Work goes from the shared parts to the screens, so every step leaves a working app.

**Look.** Cool grey surfaces with white panels, or dark blue-grey ones, and one petrol colour for actions. Everything else that has a colour means something: types, legal, illegal, shiny, not exported. The top of the editor takes the colours of the Pokémon's types. Fields are filled, without outlines.

**Pokémon.** Panels for the box and the party. A slot shows the picture and the level, with a sign for shiny and for illegal. Holding a slot opens a sheet with the Pokémon, five actions with icons, and a line that leads to its problems. A wide window shows sorting and importing as buttons.

**Editor.** Picture, name, types and legality on top, tabs in the order Main, Stats, Moves, Met, Trainer, then the rest, and a bar at the bottom with Delete and "Save to box". The menu at the top has Export and Showdown import.

**Forms.** Kotlin decides how much room a field needs from its kind, label and help text: numbers, choices, dates and switches share a line if the window allows it, texts with help do not. So no editor in C# changes. The first two actions of a section are buttons, the others are in a menu. Number cells of a list get minus and plus where there is room.

**Save data.** The second area. A panel with the trainer and the file, a search, and the editors in groups with an icon, a title and an explanation. What the app lacks is folded.

## Why this approach
- A theme alone leaves the handling as it is.
- One layout per editor means more than 50 layouts, which item 003 ruled out.
- Phases 8 and 9 of item 003 add editors for generations 6 to 9. They get the new look without more work.

## Changes by file
| Path | Change | Requirement IDs |
|---|---|---|
| `core/PkhexBridge/Pokemon/PokemonMethods.cs`, `PokemonEditor.cs`, `PokemonEditor.Stats.cs`, `PokemonEditor.Moves.cs` | modify: picture, types, gender and number of problems of the Pokémon; type of each move; order of tabs | FR-004 |
| `core/PkhexBridge/Slots/` | modify: types in the preview | FR-003 |
| `core/PkhexBridge/Forms/SaveEditors.cs`, `FormMethods.cs` | modify: group and explanation of each editor | FR-006 |
| `shared/.../core/Pokemon.kt`, `Slots.kt`, `SaveEditors.kt` | modify: the new properties | FR-003, FR-004, FR-006 |
| `shared/.../ui/Theme.kt` | modify: colours, shapes and type; create `ui/TypeColors.kt` | FR-001 |
| `shared/.../ui/Icons.kt` | modify: about 20 icons | FR-003, FR-006 |
| `shared/.../ui/Parts.kt` | create: panel, tag, bar, action row with menu, search field | FR-007, FR-008 |
| `shared/.../ui/Fields.kt`, `Form.kt`, `Pages.kt`, `Picker.kt`, `Dialogs.kt`, `PictureField.kt` | modify: filled fields, shared lines, tables, tabs | FR-007 |
| `shared/.../ui/Navigation.kt`, `App.kt` | modify: top bar, areas "Pokémon" and "Save data" | FR-005 |
| `shared/.../features/boxes/` | modify: panels, slots, sheet, tools | FR-002, FR-003 |
| `shared/.../features/pokemon/PokemonEditor.kt` | modify; create `PokemonHero.kt` | FR-004 |
| `shared/.../features/save/`, `features/forms/`, `features/exchange/` | modify: save area, editor frame, start screen, dialogs | FR-006 to FR-008 |
| `shared/src/jvmTest/`, `androidApp/src/androidTest/`, `core/PkhexBridge.Tests/` | modify: tests | all |

## Data and interfaces
Only additions to the JSON of the bridge, none to the C functions:
- `pokemon.*`: `sprite`, `types` (`[{"id", "name"}]`), `gender`, `problems` (count).
- `slots.preview`: `types`, the same.
- `save.editors`: `group`, `about` and `icon` for each editor.
- Fields: `picture` is also used for moves and held items; it exists already. `max` of an `info` draws a bar.
- Table rows: `trend`, `up` or `down`, for the effect of a nature.

## Test strategy
- C#: every offered editor has a group, an explanation and an icon; types and problems follow a change of species.
- UI tests first for each screen: the acceptance criteria that can be measured (visible without scrolling, one tap away, sizes).
- A test computes the contrast of all pairs of colours in both themes (NFR-001).
- Screenshots of all screens at 360x640, 390x760 and 1000x700, light and dark, and at 130 % text. They are compared with the mockup by eye.
- By hand on the emulator and on desktop.

## Risks and mitigations
| Risk | Likelihood | Mitigation |
|---|---|---|
| Shared lines cut off long labels in some editors | high | Room is measured by the label; screenshots of every page of the sample saves |
| Features hidden in menus are not found | medium | Menus are named; tests reach every action of today |
| UI tests need many changes | high | They look for names on screen, which mostly stay |
| Dragging breaks with the new panels | medium | Existing drag tests stay as they are |

## Constitution check
- [x] Game logic stays in C#. The app adds only colours.
- [x] No new dependency.
- Exceptions requested: new properties in three answers of the bridge, listed above.

## Rollback
The branch `feat/redesign-ui` has one commit per phase of the tasks and can be dropped or reverted. No stored data changes.

## Change log
<!-- Add rows with the skill's scripts/revise.sh. Keep this table as the last thing in the file. -->
| Version | Date | Level | What changed and why | Affects | Approved on |
|---|---|---|---|---|---|
| 1.0 | 2026-12-30 | initial | First version | — | 2026-12-30 |
| 1.1 | 2026-12-30 | minor | Types are objects with a number and a name instead of two lists; bars and the effect of a nature are described by the form (max of info, trend of a row), so the stats and moves pages need no files of their own; Export of a Pokémon is in the menu at the top | T004, T008, T009 | n/a (minor) |
