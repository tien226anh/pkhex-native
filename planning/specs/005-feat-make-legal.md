# 005-feat-make-legal

- **Repo:** pkhex-native
- **Type:** feat
- **Created:** 2026-12-31
- **Status:** implementing
<!-- Status: specifying, awaiting approval, implementing, done -->

## Context
The card names the first problem of an illegal Pokémon and offers one suggestion, but only for moves, relearn moves, the
ball and the place where it was met, and only if that solves this one problem
(`core/PkhexBridge/Pokemon/PokemonEditor.Card.cs:43`). The other suggestions are in the section "Legality"
(`PokemonEditor.Legality.cs:17-34`) and have to be tried one by one. Nothing helps with a wrong PID, nature, IVs or
shininess, or with a new Pokémon that matches no way to get it in a game.

PKHeX.Core can list every way to get a species (`EncounterMovesetGenerator`) and make a Pokémon from it
(`IEncounterConvertible`). A throwaway script tried both on broken Pokémon, with 1.5 s for each:

| Broken Pokémon | Solved | How |
|---|---|---|
| 52 illegal test files of PKHeX | 47 | 9 with suggestions, 38 made again |
| 119 legal ones with one thing changed (shiny, IVs, nature, ball, place, moves, level) | 116 | 76 with suggestions, 40 made again |
| New ones in games of generations 1 to 7 and Sword/Shield, in boxes of the main games | nearly all | mostly made again |
| New ones in Let's Go, Brilliant Diamond, Legends: Arceus, Scarlet/Violet, Legends: Z-A | few | see below |

Half of them took less than 25 ms on a Mac, the slowest 1.6 s. Of those made again, 96 % kept shininess, nature and
gender. The newest games fail because the script began with old games, which need a transfer through Pokémon HOME, and did
not work out size, CP, AVs and Plus moves again. With the encounters of the game itself, legal ones were found for
Brilliant Diamond, Scarlet/Violet and Legends: Arceus. Let's Go and Z-A still need the values worked out.

## Spec
- FR-001: Every illegal Pokémon that can be edited has a button "Fix" beside its first problem on the card. It replaces the single suggestion there. The suggestions in the section "Legality" stay.
- FR-002: "Fix" changes nothing yet. It shows what would change, as "Ball: Master Ball to Poké Ball", one line for each value. The user accepts or cancels.
- FR-003: After accepting, PKHeX finds the Pokémon legal, and it is exactly what was shown. This is one step to undo, and a message offers Undo.
- FR-004: As little as possible changes. Suggestions are tried first. Only if they are not enough, the Pokémon is made again from a real way to get it, which prefers one that keeps the most of: trainer, shininess, moves, nature, ability, gender, IVs. Species, form, nickname, level, EVs and held item stay unless they are the problem.
- FR-005: What is lost although the user may care about it (shininess, moves, trainer, a higher level) comes first in the list and is marked.
- FR-006: If nothing is found, the app says so and names the problem that is left. Nothing changes.
- FR-007: A transfer tracker of Pokémon HOME is never made up. A Pokémon that needs one counts as not solvable.
- NFR-001: The search ends after 5 seconds, shows that it is running, and does not block the app.
- NFR-002: It solves at least 45 of the 52 illegal test files of PKHeX, and a new Pikachu at level 50 in every kind of save with boxes that has a way to get one.

Out of scope:
- Fixing a whole box at once. It can follow once this works for one.
- Eggs that are illegal, beyond the suggestions there are today.
- Choosing between several solutions.

## Plan
The branch is `feat/make-legal`, from `main`, which has the card of item 004. All rules about legality come from
PKHeX.Core; the new code only searches with them.

**C#**
- `Pokemon/Legalizer.cs` (new): takes a Pokémon, the save and a time limit, and returns the best legal version, or none.
  1. On a copy, apply the suggestions that belong to the problems found, up to three rounds.
  2. If that is not enough, go through the encounters: first the versions of this game, then others that can reach it. First with the moves it has, then with any. Make each with the wanted shininess, nature, gender, ability and IVs, then without conditions.
  3. Give it what the user had (level, EVs, item, nickname, form, evolution), work out derived values again (size, CP, AVs, Plus moves), and apply step 1 to it.
  4. Rate what was kept, stop at a perfect one or at the time limit.
- `PokemonEditor.Legality.cs`: the suggestions become methods that `Legalizer` can use without a form.
- `Pokemon/Changes.cs` (new): compares two Pokémon and names the differences.
- `PokemonMethods.cs`, `Protocol.cs`: the request `pokemon.fix {save, open}` answers `{changes: [{label, before, after, important}], problem}`. `pokemon.fix.apply {save, open}` stores exactly the version that was shown and answers like `pokemon.set`. It is refused if the Pokémon changed in between.
- `PokemonIssue.Fix` goes from the JSON, because the button no longer depends on it.

**Kotlin**
- `core/Pokemon.kt`, `features/pokemon/EditorState.kt`: the two requests.
- `features/pokemon/PokemonCard.kt`: the button. `features/pokemon/FixDialog.kt` (new): progress, list, or why there is none.

**Needs approval (constitution):** the JSON between C# and Kotlin gets two requests and loses one field. No new
dependency.

**Risks**
- The search blocks other requests for the same save while it runs. The app shows progress and the limit is 5 seconds. Phones are slower than the Mac this was measured on.
- PKHeX.Core can take very long to find a PID for some conditions; one case hung the script. The search runs with a limit that also covers this, and tries without conditions if it is reached.
- The PID, encryption constant and similar values are random. The version that was shown is kept, so the user gets that one.

## Approval
- [x] Spec and plan approved by the user on 2026-12-31, by asking to implement this plan

## Tasks
- [x] T001 (NFR-002, FR-003, FR-004, FR-007) Tests for `Legalizer`: illegal files, one thing broken in legal ones, new Pokémon in every kind of save, no invented tracker
- [x] T002 (FR-004) Suggestions usable without a form; step 1
- [x] T003 (FR-004, NFR-001) Steps 2 to 4 with the time limit
- [x] T004 (FR-002, FR-005) `Changes.cs` with tests
- [x] T005 (FR-002, FR-003, FR-006) The two requests with tests: exactly what was shown, one step to undo, refused after another change
- [x] T006 (FR-001 to FR-006) Button and dialog with tests; screenshots in both themes and with large text
- [ ] T007 (all) `mise run test`, `build-desktop`, `build-android`; by hand on the emulator; README

## Verification
| Requirement | Evidence | Pass |
|---|---|---|
| FR-001 | `PokemonCardTest.aProblemIsFixedInOneStep`, `CardTests.Only_an_illegal_Pokemon_has_a_problem`; screenshot `card-issue` | [x] |
| FR-002 | `PokemonCardTest.aProblemIsFixedInOneStep` (Cancel changes nothing), `FixTests.It_does_exactly_what_it_has_shown_in_one_step` | [x] |
| FR-003 | `FixTests.It_does_exactly_what_it_has_shown_in_one_step` in 12 games, `It_is_refused_after_another_change`; the message with Undo in `PokemonCardTest` | [x] |
| FR-004 | `LegalizerTests.One_wrong_value_is_solved_and_the_rest_stays`, `Too_many_EVs_are_lowered_and_nothing_else_changes`; the lists of changes that `LegalizerTests` prints, read through | [x] |
| FR-005 | `FixTests.What_the_user_may_miss_comes_first_and_is_marked`, `Becoming_shiny_or_learning_a_move_is_no_loss`; screenshots `fix-changes-*` in both themes and with large text | [x] |
| FR-006 | `FixTests.Without_a_solution_it_names_the_problem_and_changes_nothing`; screenshots `fix-nothing-*` | [x] |
| FR-007 | `LegalizerTests` checks every result for a tracker; `What_comes_through_HOME_is_not_made_up` | [x] |
| NFR-001 | Limit of 5 s in `PokemonEditor.Fix.cs`, `LegalizerTests.Without_time_nothing_is_found_and_the_problem_is_named`; the slowest result in `LegalizerTests` took 1.6 s on a PC; `PokemonCardTest.aSearchThatWasClosedShowsNothing`. Not measured on a phone | [ ] |
| NFR-002 | `LegalizerTests`: 46 of 52 files, and a Pikachu in every kind of save with boxes | [x] |

## Notes
`mise run test` passes (1446 C# tests with 1 skipped because the pictures are not downloaded, 112 Kotlin tests), and
`build-desktop` (Linux) and `build-android` succeed.

Left of T007: trying it by hand on an Android device or emulator, and how long the search takes there (NFR-001).

Details that differ from the plan (minor, same approach):
- Not solved of the 52 files: four eggs, which are out of scope, a Nidoran♂ of generation 3 whose gender does not fit its PID, and a Meowstic with a wrong relearn move.
- PKHeX.Core cannot be interrupted while it makes a Pokémon. Each one is made on its own thread, which is left behind after 500 ms. At most two of them may go on in the background; then the search goes on without conditions. It does not ask for what an encounter never gives (such as a hidden ability), which was the usual reason for not ending.
- Closing the dialog hides the search but does not stop it. Other changes wait until it ends, 5 s at most.
- The search may choose a higher level or another move to keep a Pokémon shiny. Both are marked in the list.
- A Pokémon that is made again is met today.

`StoringTests.Changes_are_fast_enough` failed once (206 ms, limit 100 ms) while the Kotlin tests ran at the same time. Without
them it passed every time, also right after the tests of the search.
