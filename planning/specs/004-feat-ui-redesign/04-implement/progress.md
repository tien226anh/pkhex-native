# Progress: 004-feat-ui-redesign

<!-- Append an entry at the end of each working session. -->

## Log
| Date | Tasks completed | Notes |
|---|---|---|
| 2026-12-30 | T001 to T013 | The editor of the user (Zed) formats Kotlin files when it saves them, so some files of this branch only differ in line breaks |
| 2026-12-31 | T014 | A test walks through every editor of nine sample saves, page by page (long lists for up to seven screens), at three sizes and with large text on the smallest. Another one covers boxes, sheet, the first four pages of the Pokémon editor and the save area in both themes. They check that nothing is cut off and that everything that can be tapped is large enough and has a name. The sample of Sword is left out: PKHeX.Core does not recognise its own empty save. No label of an action was lost |
| 2026-12-31 | T015 | Everything but iOS, which needs the workflow on GitHub |
| 2026-12-31 | none | The user finds the built layout still hard to use. Three new ones to choose from are in `02-plan/layouts.html`: A card, B workbench, C list. The choice leads to a major revision of spec and plan, which needs approval before any code |
| 2026-12-31 | none | The user chose a mix of A and B and ruled out C. It is drawn in `02-plan/mockup-2.html`. Next: approval of the mockup, then spec and plan 2.0 |
| 2026-12-31 | none | The party goes above the box by default. The box menu has one switch that moves it below, and the app remembers the choice. This is the first setting the app stores. Added to `02-plan/mockup-2.html` |
| 2026-12-31 | none | The user approved the layout in `mockup-2.html`. Spec and plan 2.0 and tasks T016 to T030 are written and wait for approval. Found on the way: PKHeX counts a catch each time a slot is written, and the bag closes its gaps when it is stored. Both matter once every change is stored |
| 2026-12-31 | T016 to T018, T020 | Spec and plan 2.0 are approved. Changes are stored at once, with one step to undo for each. A change takes 0.2 to 25 ms in the core on a Mac. All ids of fields and actions of version 1 are still there |
| 2026-12-31 | T019, T021 to T029 | The interface of version 2. Screenshots of all screens at four sizes, in both themes and with large text were compared with the mockup |
| 2026-12-31 | none | Using it on the emulator (320x640) showed what tests had missed, now fixed and tested: a new Pokémon kept the name of the template of PKHeX in generations 1 to 3 (older than the redesign); long reasons for a problem were cut off beside their button; after moving the party the list was scrolled halfway |
| 2026-12-31 | T030 | Everything but iOS, which needs the workflow on GitHub. Not tried yet: a real save file, and the desktop app by hand |

## Deviations from the plan
| Task | What changed | Why | Spec or plan updated? |
|---|---|---|---|
| T004 | Two more additions to the JSON: `trend` of a table row, and `max` of an info field | The bars and the effect of a nature then need no page of their own | Plan 1.1 |
| T009 | No `StatsPage.kt` and `MovesPage.kt`. The renderer for all forms draws bars and types | Other editors can use them too | Plan 1.1 |
| T006 | Lists of lines instead of a grid | A lazy grid cannot draw panels around its parts | No |
| T008 | Export is in the menu at the top, not in the bottom bar | It opens a dialog, and next to it is Showdown import, which belongs with it | Plan 1.1 |
| T007 | An open sheet stays a sheet when the mouse moves, and presses on something above the slots no longer reach them | Compose also passes a mouse press on a sheet or menu to the layer below, disguised as a move. The Pokémon was then put into the slot under the button | No, a fix |
| T011 | Buttons in forms all have an outline. The first one had a fill in the mockup | It looked like a tab that is chosen, for example "Name" under "Sort by" | No, a detail of the look |
| T011 | "Play" of the Chatter editor is before the exports | It would be hidden in the menu. The order in one editor changes, but not how it works (FR-007) | No |
| T007 | Sorting shows its first group, the others are folded | More than 25 buttons at once were hard to read | No |
| T009 | Fixed: after "Save to box" the totals of the stats were 0 until the Pokémon was opened again | Older than the redesign, but the bars made it plain to see | No, a fix |
| T017, T018 | Requests that change something take the page that is open, in `open`, and answer with it | The card and an open section are on screen together, so both have to be up to date | No, a detail of the JSON |
| T027 | A dialog of its own for a Showdown set in an empty slot (`Exchange.Paste`) | The one for importing also offers files, which are buttons of their own there | No |
| T027 | "Suggest …" beside a problem still says what it will do and asks | As in version 1. It replaces all moves, for example | No |
| T024 | "This file" is always at the bottom of the list on the left | It would be hidden below a long list of editors | No, a detail of the look |
| T018 | "Has a nickname" is grey in generation 3 if the name is that of the species, as before in generations 1 and 2 | These games only compare the name, so turning it on did nothing | No, a fix |

## Follow-ups found (out of scope)
- Reports about legality start every line with "Invalid:". They come from PKHeX.Core as they are.
- `BasicTextField` in `ui/Fields.kt` uses a form that Compose now calls deprecated. It still works.
