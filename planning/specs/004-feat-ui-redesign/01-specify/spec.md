# Spec: 004-feat-ui-redesign (feature)

- **Version:** 2.0

## Summary
Version 1 gave the app a look of its own, but the layout stayed hard to use: seven tabs per Pokémon, hidden actions, and several levels of saving. Version 2 keeps the look and changes the layout. The whole Pokémon is on one card, one list leads to everything else in the save, and every change is stored at once and can be undone.

The approved mockup is [mockup-2.html](../02-plan/mockup-2.html). Where it and this text differ, this text counts.

## User stories
### US-001: Edit a Pokémon (priority: P1)
As a player, I want to see and change everything that matters about a Pokémon in one place, without tabs.

Acceptance criteria:
- AC-101: Given a Pokémon, then one page shows its picture, name, level, types, legality, species, nature, ability, held item, stats and moves. What a game does not have is left out.
- AC-102: Given a wide window of 1240x760, then all of AC-101 is visible without scrolling. At 390x760, everything down to the last stat is.
- AC-103: Given one of these values, when I tap it, then I can change it right there. A choice takes one more tap, or typing to search.
- AC-104: Given the stats, then EVs and IVs have sliders and a switch between the two. The totals follow while I drag. The number beside a slider can be typed. A slider stops where the EVs reach their limit; typing can go beyond it, as in PKHeX, and says so.
- AC-105: Given an illegal Pokémon, then the card names the first problem. If PKHeX has a suggestion that solves a problem with moves, relearn moves, the ball or the place where it was met, a button beside it offers that one.
- AC-106: Given everything else that can be edited today, then it is below the moves in sections that fold open one at a time. A closed section says in one line what is in it.
- AC-107: Given a Pokémon on a phone, then arrows and a swipe on its top lead to the next and the previous one in the same box or party.

### US-002: Find and handle Pokémon (priority: P1)
As a player, I want to see my team and my boxes together and move Pokémon without searching for the way.

Acceptance criteria:
- AC-108: Given a save with a party, then the party is above the box, looks different from it, and stays when I change the box.
- AC-109: Given the menu of the box, when I choose "Move party below", then the party is below the box, also after the app was closed and for every save. The menu then offers "Move party above".
- AC-110: Given the boxes, then their names are tabs directly above the box, with arrows at both sides. Boxes without Pokémon are quieter. With 200 boxes, any box can still be reached in at most three taps.
- AC-111: Given a Pokémon on screen, then Move, Copy, Replace, Export and Delete are visible below it.
- AC-112: Given Move or Copy, then I choose the new slot by tapping it, also in another box or the party, and can cancel. With a mouse, dragging works as before.
- AC-113: Given an empty slot, when I tap it, then I can create a Pokémon, import a file or paste a Showdown set. Creating starts with the choice of the species; cancelling that changes nothing.
- AC-114: Given that I moved, copied, replaced or deleted a Pokémon, then a message says so and offers Undo.

### US-003: Change the rest of the save (priority: P1)
As a player, I want to reach every editor from one place and not lose sight of where I am.

Acceptance criteria:
- AC-115: Given a wide window, then a list on the left has the boxes, all editors of the save in their groups, and the file. It stays visible in every editor and marks the current one.
- AC-116: Given a phone, then Boxes, Items, Trainer and More are at the bottom, as far as the save has them. More lists all editors with a short explanation, and the file.
- AC-117: Given an editor, then its values are lines with the name on the left and the value on the right, and are changed in place. Items have minus and plus. Long lists have a search.
- AC-118: Given an item, when its count reaches 0, then its line stays where it is until I leave the page, so the next tap does not hit another item.
- AC-119: Given "This file", then it has what the old area "Save data" had besides the editors: facts about the file, opening and finding saves, overwriting the original, and the choice between several saves in one file.

### US-004: Never think about saving (priority: P1)
As a player, I want my changes to count at once, so that only Export remains.

Acceptance criteria:
- AC-120: Given any change to a Pokémon or in an editor, then it is in the open save as soon as I make it. For typed text, that is when I leave the field; for a slider, when I let go. There is no "Save to box" and no "Apply".
- AC-121: Given a change, when I tap Undo, then exactly that change is undone and the page I am on shows it. Several changes of the same value in a row are one step.
- AC-122: Given a value that cannot be stored, then nothing changes and the reason is shown at the value.
- AC-123: Given changes that are not exported, then the top bar says so, and opening another save asks first.
- AC-124: Given several edits of one Pokémon, then the counters inside the game (caught, hatched, traded) do not grow with each of them, and a species chosen by mistake and corrected at once is not in the Pokédex.
- AC-125: Given a Pokémon whose original trainer is changed and changed back, then it is the same as before.

## Functional requirements
- FR-101: One card per Pokémon, as in AC-101 to AC-107.
- FR-102: Party, boxes and slots, as in AC-108 to AC-110. The pictures and signs of the slots stay as in version 1.
- FR-103: Actions for slots, as in AC-111 to AC-114. The right-click menu and the sheet after a long press stay as shortcuts.
- FR-104: Navigation, as in AC-115, AC-116 and AC-119.
- FR-105: All forms follow AC-117 and AC-118 without changes to the look of single editors.
- FR-106: Changes are stored at once and can be undone, as in AC-120 to AC-125.
- FR-107: The app remembers the place of the party. This is its first setting.
- FR-108: Export, undo and redo are always visible with the boxes and in every editor. On a phone, a single Pokémon and the editors under More show undo only.

## Non-functional requirements
- NFR-001: Text has a contrast of at least 4.5:1, signs and borders that carry meaning 3:1, in both themes.
- NFR-002: Everything that can be tapped is at least 44 dp in one direction and 36 dp in the other, and has a name for screen readers.
- NFR-003: Nothing is cut off at 360x640, 390x760, 1000x700 and 1240x760, nor with text at 130 %, except names that say so with an ellipsis.
- NFR-004: No feature gets lost.
- NFR-005: At least 20 changes can be undone for saves up to 4.5 MB.
- NFR-006: A change is visible within 100 ms on desktop for the largest sample save.
- NFR-007: Settings that are missing or damaged never keep the app from starting. It then uses the defaults.

## Edge cases
- No pictures in the build; a Pokémon with an unknown species; long names in other languages.
- Saves without boxes, without a party, with one box, or with 200 boxes.
- Games that store boxes without gaps (generations 1 and 2): a new Pokémon can land in another slot than the one tapped, and the card follows it.
- Generations 1 and 2 have no natures or abilities, share IVs between stats, and have EVs up to 65535. Let's Go has AVs, Legends: Arceus also has GVs.
- Slots that cannot be edited, such as the daycare of some games: they offer Copy and Export only.
- Undo while an editor is open, also one that has compared with a file or searched.
- The app closes in the middle of an edit: the recovery copy on phones has every stored change.

## Out of scope
- Selecting several Pokémon, and a list or table of Pokémon. The user ruled out that layout.
- Other settings, such as the theme (phase 11 of item 003).
- Showing what an undo will undo.
- Translations.

## Open markers
None.

## Change log
<!-- Add rows with the skill's scripts/revise.sh. Keep this table as the last thing in the file. -->
| Version | Date | Level | What changed and why | Affects | Approved on |
|---|---|---|---|---|---|
| 1.0 | 2026-12-30 | initial | First version | — | 2026-12-30 |
| 2.0 | 2026-12-31 | major | The user found the layout of version 1 hard to use. New layout, chosen from three mockups: the whole Pokémon on one card, one list that leads to all editors, changes stored at once | US-001 to US-004, all criteria (renumbered from AC-101), NFR-005 to NFR-007 | 2026-12-31 |
