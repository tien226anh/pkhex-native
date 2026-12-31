# Progress: 004-feat-ui-redesign

<!-- Append an entry at the end of each working session. -->

## Log
| Date | Tasks completed | Notes |
|---|---|---|
| 2026-12-30 | T001 to T013 | The editor of the user (Zed) formats Kotlin files when it saves them, so some files of this branch only differ in line breaks |
| 2026-12-31 | T014 | A test walks through every editor of nine sample saves, page by page (long lists for up to seven screens), at three sizes and with large text on the smallest. Another one covers boxes, sheet, the first four pages of the Pokémon editor and the save area in both themes. They check that nothing is cut off and that everything that can be tapped is large enough and has a name. The sample of Sword is left out: PKHeX.Core does not recognise its own empty save. No label of an action was lost |
| 2026-12-31 | T015 | Everything but iOS, which needs the workflow on GitHub |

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

## Follow-ups found (out of scope)
- Reports about legality start every line with "Invalid:". They come from PKHeX.Core as they are.
- `BasicTextField` in `ui/Fields.kt` uses a form that Compose now calls deprecated. It still works.
