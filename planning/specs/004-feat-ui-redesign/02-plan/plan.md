# Plan: 004-feat-ui-redesign

- **Version:** 2.0
- **Based on spec version:** 2.0

## Approach
[mockup-2.html](mockup-2.html) shows the result; open it in a browser. The theme, icons, slots, pictures and most shared parts of version 1 stay. Work goes from the inside out: first storing at once in the bridge, then the card, then the navigation, then the forms. Every phase leaves a working app.

**Storing at once (C#).** `pokemon.set`, `pokemon.action`, `pokemon.import`, `form.set`, `form.action` and `form.import` store their change as one step of `History` and return the new state of the save with the page. If storing fails, the edit is taken back. Five things need care:
1. *Steps.* A change of the same field of the same Pokémon or editor directly after the last one replaces that step. It starts from the state before the step, so a wrong species leaves no trace in the Pokédex. Undo, redo, exporting or any other change ends the row. Actions such as "Random IVs" are always steps of their own.
2. *Records.* PKHeX counts a catch, hatch or trade whenever it writes a slot. The flag for that is only set for a Pokémon that is new in the save, no longer for every edit. The flag for the Pokédex is set when the species, form, gender, shininess, language or egg flag changed, or when it is new.
3. *Trainer.* For some edits PKHeX treats the Pokémon as if it had just been traded. That is always worked out from the Pokémon as the user edited it, never from one that was already adapted, so that changing the trainer in several steps gives the same result as in one.
4. *Save editors.* An editor keeps its own copy of the save and writes it to the history after each change. When the history has moved on for another reason, such as undo, the editor opens itself again on the current save, on the same page with the same search. What is not part of the save, such as a file to compare with, is given to the new one.
5. *Bag.* Empty places are closed up only in what is written, not in the list on screen.

**While dragging a slider.** `pokemon.set` with `preview` works on a copy, stores nothing and returns the new totals. The app sends the latest position only, one call at a time, and stores when the user lets go.

**The card.** A new page `card` in C# has the fields of AC-101, so Kotlin still knows no rules. `PokemonCard.kt` places them by their ids and leaves out what is missing. The old pages stay as the folded sections, without the fields that are on the card: Details, More stats, More moves, Origin, Trainer, Looks, Legality. Each one brings a line that sums it up. Only the open one is built.

**Navigation.** Three layouts by width:

| Width | Layout |
|---|---|
| from 1100 dp | List on the left, box, card |
| 720 to 1099 dp | Bar at the bottom, box and card side by side |
| below 720 dp | Bar at the bottom, one thing at a time |

The place in the app is one value: the boxes, More, this file, or an editor. The list comes from `save.editors`, so later generations appear by themselves. The desktop window opens at 1240x800.

**Forms.** Fields become lines: name on the left, value on the right. Numbers and texts are typed in place, choices open the list to pick from, switches stay switches. Pages, tables, actions and search keep working as they are, so no editor in C# changes, apart from the bag.

**Settings.** `Settings.kt` reads and writes one JSON file in the folder that FileKit gives the app, on all three platforms. It has one value, `partyBelow`.

### Additions to the mockup
- "This file" at the end of the list and of More. The mockup had no place on desktop for the actions of the old area "Save data".
- The layout for 720 to 1099 dp, for tablets and small windows.
- Other places for Pokémon, such as the daycare, stay below the box.

## Why this approach
- *Store in the app instead* (call `pokemon.store` after each edit): simpler, but counts records with every edit, adds a step for each tap on plus, and can leave a half-stored edit after an error.
- *Undo steps that hold only the difference*: saves memory, but every one of the 50 editors would have to say what it changed. Copies are fast enough: a quick measurement on this Mac, for the 15 kinds of sample save it could open, gave 0.5 to 4 ms per store, and 13 ms for the largest (Battle Revolution, 3.5 MB). Phones and Switch saves of generation 9 are not measured yet; T016 does that.
- *Build the card in Kotlin from the existing pages*: needs three pages at once, each with calls of its own, and puts knowledge about generations into the app.

## Changes by file
| Path | Change | Requirement IDs |
|---|---|---|
| `core/PkhexBridge/History.cs` | modify: replace the last step | FR-106 |
| `core/PkhexBridge/Pokemon/PokemonEditor.cs`, `PokemonMethods.cs` | modify: store with each change, flags, trainer, preview; no more `pokemon.store` | FR-106, AC-104 |
| `core/PkhexBridge/Pokemon/PokemonEditor.Card.cs` | create: the card, summaries of the sections, first problem with its suggestion | FR-101 |
| `core/PkhexBridge/Pokemon/PokemonEditor.{Main,Stats,Moves,Legality}.cs` | modify: without the fields on the card; suggestions shared with the card | FR-101 |
| `core/PkhexBridge/Forms/SaveForm.cs`, `FormMethods.cs` | modify: store with each change, open again; no more `form.commit` | FR-106 |
| `core/PkhexBridge/Forms/Shared/ItemsForm.cs`, `EventFlagsForm.cs` | modify: places in the bag; the file to compare with | AC-118, FR-106 |
| `core/PkhexBridge/Exchange/`, `SaveMethods.cs`, `Slots/BoxMethods.cs` | modify: importing into a slot stores; recovery copy without unfinished edits; number of Pokémon per box | FR-103, FR-106, AC-110 |
| `shared/.../core/{Pokemon,SaveEditors,Boxes,Saves,SelfCheck}.kt` | modify: the new answers | FR-101, FR-106 |
| `shared/.../Settings.kt` | create | FR-107 |
| `shared/.../Platform.kt`, `Platform.{jvm,android,ios}.kt` | modify: where the settings are | FR-107 |
| `shared/.../AppState.kt`, `App.kt` | modify: place in the app, fewer questions about lost changes, message with Undo | FR-104, FR-106, AC-114 |
| `shared/.../ui/Navigation.kt` | rewrite: three layouts, list, bar | FR-104 |
| `shared/.../ui/{Fields,Form,Parts,Pages,Picker}.kt` | modify: lines, folding sections, slider, small dialogs for values | FR-101, FR-105 |
| `shared/.../features/pokemon/PokemonEditor.kt` | replace by `PokemonCard.kt` and `EmptySlot.kt`; modify `PokemonHero.kt`, `EditorState.kt` | FR-101, FR-103 |
| `shared/.../features/boxes/` | modify: party, tabs, menu, actions | FR-102, FR-103 |
| `shared/.../features/forms/` | modify: editor beside the list, without Apply | FR-104, FR-106 |
| `shared/.../features/save/SaveScreen.kt` | split into `MoreScreen.kt` and `FileScreen.kt` | FR-104 |
| `shared/.../features/exchange/` | modify: importing into a slot stores at once | FR-103 |
| `desktopApp/` | modify: size of the window | FR-104 |
| `core/PkhexBridge.Tests/`, `shared/src/jvmTest/`, `androidApp/src/androidTest/` | modify: tests | all |
| `README.md` | modify, where it describes saving | FR-106 |

## Data and interfaces
The C functions and the save files stay the same. The JSON between C# and Kotlin changes; nothing else uses it:

| Method | Change |
|---|---|
| `pokemon.set`, `.action`, `.import` | return `{save, pokemon}`; `set` takes `preview` |
| `pokemon.*` | new `card` (a page), `issue` (`{text, action?}`), and `summary` for each page; `dirty` goes |
| `pokemon.store`, `form.commit` | go |
| `form.set`, `.action`, `.import` | return `{save, form}`; `dirty` goes |
| `form.cancel` | becomes `form.close` |
| `boxes.layout` | new `count` for each box |

New stored data: `settings.json` in the app's own folder, `{"partyBelow": false}`. Unknown values are ignored.

## Test strategy
- C#, for every kind of sample save: each edit is stored; undo gives back the same bytes; the same field twice is one step; the records of generations 6 to 8 do not grow, tested on PKHeX's blank saves; the trainer changed and changed back; an editor after undo; the bag at 0.
- C#: the card has the right fields for each generation, and together with the sections it has every field and action of version 1 (NFR-004).
- UI tests first for each criterion that can be measured: visible without scrolling, number of taps, sizes, the switch for the party after a restart.
- Settings: missing, damaged, and from a newer version.
- Speed: a test prints the time per change for every sample save (NFR-006).
- Screenshots at 360x640, 390x760, 1000x700 and 1240x760, light and dark, and at 130 % text, compared with the mockup by eye.
- By hand on the emulator and on desktop, including dragging, which was not tested in the mockup.

## Risks and mitigations
| Risk | Likelihood | Mitigation |
|---|---|---|
| A change is stored that the user did not mean | medium | Undo is always visible; messages with Undo after actions that remove or move something |
| Storing often changes more of the save than the edit, in a game not thought of | medium | Test for all sample saves: after a store, only the slot, Pokédex and checksums differ |
| Large saves have few undo steps | medium | Changes of the same value share a step; NFR-005 is tested |
| Some editors do not survive opening again after undo | medium | Test for every editor: change, undo, change |
| Six slots, the list and the card are too narrow at 1100 dp | medium | Screenshots at that width; the limit can move |
| Many tests press "Save to box" or "Apply" | high | The test helpers change first, in one place |
| iOS is not built with version 1 yet | medium | Run the workflow on GitHub before merging; only the user can start it |

## Constitution check
- [x] Game logic stays in C#, from the unmodified PKHeX.Core.
- [x] No new dependency. FileKit and the JSON library are in use already.
- [x] Tests come before the code in each task.
- Exceptions requested: the changes to the JSON of the bridge listed above, and the new file with settings.

## Rollback
One commit per phase on `feat/redesign-ui`, on top of version 1 (`4b12b72`). Each can be reverted. The file with settings can be deleted at any time.

## Change log
<!-- Add rows with the skill's scripts/revise.sh. Keep this table as the last thing in the file. -->
| Version | Date | Level | What changed and why | Affects | Approved on |
|---|---|---|---|---|---|
| 1.0 | 2026-12-30 | initial | First version | — | 2026-12-30 |
| 1.1 | 2026-12-30 | minor | Types are objects with a number and a name instead of two lists; bars and the effect of a nature are described by the form (max of info, trend of a row), so the stats and moves pages need no files of their own; Export of a Pokémon is in the menu at the top | T004, T008, T009 | n/a (minor) |
| 2.0 | 2026-12-31 | major | Follows spec 2.0 and mockup-2.html | All sections, T016 to T030 | 2026-12-31 |
