# Spec: 004-feat-ui-redesign (feature)

- **Version:** 1.0

## Summary
The app gets a look of its own and becomes quicker to use. Pokémon are the centre of it, related things are together, and the most common actions are always in reach.

## User stories
### US-001: Find and handle Pokémon (priority: P1)
As a player, I want to recognise my Pokémon at once and act on them directly, so that I do not have to read or search.

Acceptance criteria:
- AC-001: Given an open box, then the picture is the largest part of every slot, no name is cut off, and empty slots are quieter than full ones.
- AC-002: Given an illegal or shiny Pokémon, then a small sign shows it, and the slot is not a block of colour.
- AC-003: Given a phone, when I hold a Pokémon, then I see who it is and all actions without scrolling at 390x760. The problems are one tap away.
- AC-004: Given a wide window, then sorting and importing are visible beside the name of the box.

### US-002: Edit a Pokémon (priority: P1)
As a player, I want to see the Pokémon while I edit it and reach its values quickly.

Acceptance criteria:
- AC-005: Given the editor, then its top shows the picture, name, level, types and whether it is legal. Tapping the last opens the legality page.
- AC-006: Given 390x760, then species, nickname, level, nature, ability and held item are visible without scrolling.
- AC-007: Given the stats page, then a bar shows each stat, the nature's effect is marked, and the used EVs show the limit.
- AC-008: Given the moves page, then each move shows its type.
- AC-009: Given changes, then the button that saves them is always visible.

### US-003: Change the rest of the save (priority: P1)
As a player, I want to find the right editor without knowing what PKHeX calls it.

Acceptance criteria:
- AC-010: Given an open save, then Export can be reached from both main areas with one tap.
- AC-011: Given the save area, then editors are in groups, each with an icon and a short explanation, and can be searched.
- AC-012: Given any editor, then short fields share a line, choices are recognisable, and long rows of actions are folded into a menu.
- AC-013: Given items, then the count can be changed with minus and plus.

## Functional requirements
- FR-001: The app has a theme of its own in light and dark, following the system.
- FR-002: Boxes and party show Pokémon as in AC-001 and AC-002.
- FR-003: Actions for a slot follow AC-003 and AC-004.
- FR-004: The Pokémon editor follows AC-005 to AC-009.
- FR-005: Both main areas share a top bar with the game, its state, undo, redo and Export.
- FR-006: The save area follows AC-011.
- FR-007: All forms follow AC-012 and AC-013 without changes to single editors.
- FR-008: The start screen, dialogs and lists use the same parts.

## Non-functional requirements
- NFR-001: Text has a contrast of at least 4.5:1, signs and borders that carry meaning 3:1, in both themes.
- NFR-002: Everything that can be tapped is at least 44 dp in one direction and 36 dp in the other, and has a name for screen readers.
- NFR-003: Nothing is cut off at 360x640, 390x760 and 1000x700, nor with text at 130 %, except names that say so with an ellipsis.
- NFR-004: No feature gets lost.

## Edge cases
- No pictures in the build: slots show the species, the editor shows none.
- Saves without boxes, without a party, or with 200 boxes.
- Long names in other languages.
- A Pokémon with an unknown species.

## Out of scope
- New features, such as recent saves, or a setting for the theme (settings are phase 11 of item 003).
- Special layouts for single save editors.
- Translations.

## Open markers
None.

## Change log
<!-- Add rows with the skill's scripts/revise.sh. Keep this table as the last thing in the file. -->
| Version | Date | Level | What changed and why | Affects | Approved on |
|---|---|---|---|---|---|
| 1.0 | 2026-12-30 | initial | First version | — | 2026-12-30 |
