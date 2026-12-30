# Spec: 003-feat-pkhex-features (feature)

- **Version:** 1.0

## Summary
Turn the read-only viewer into a full save editor that can do what PKHeX for Windows does at version 26.12.02, on desktop, Android and iOS, without putting the user's original save at risk.

## User stories
Ordered by priority. Each can be delivered and shown on its own.

### US-001: Save changes safely (P1)
As a player, I want to export an edited save and undo mistakes, so that I never lose my game.
- AC-001: Given an opened save with no edits, when I export it, then PKHeX reads the result as the same save with the same Pokémon and trainer data.
- AC-002: Given edits, when I undo and redo them, then the save data matches each earlier state exactly.
- AC-003: Given unsaved edits, when I open another save or close the app window, then I am asked before they are lost.
- AC-004: Given a save opened on desktop, when I choose to overwrite it, then I must confirm and a backup of the original is written first.

### US-002: Edit a Pokémon (P1)
As a player, I want to view and change every property of a Pokémon and see whether it is legal.
- AC-005: Given any supported format, when I change a field and store the Pokémon, then the value is present after export and reopening.
- AC-006: Given an illegal Pokémon, when I open its legality report, then I see every problem and can apply PKHeX's suggestions for moves, relearn moves, met data and ball.
- AC-007: Given a field the format does not have, then it is not shown.

### US-003: Manage boxes and party (P1)
As a player, I want to move, copy, delete and sort Pokémon.
- AC-008: Given two slots, when I drag one onto the other (or use the menu on a phone), then they swap, and undo restores both.
- AC-009: Given a locked or team slot, when I try to overwrite it, then it stays unchanged and I am told why.
- AC-010: Given a phone in portrait, then a 30-slot box shows six columns without scrolling sideways.

### US-004: Import and export (P1)
As a player, I want to exchange Pokémon with files, Showdown and QR codes.
- AC-011: Given a Pokémon file from another generation, when I import it, then it is converted, or I am told why it cannot be.
- AC-012: Given a Showdown set, when I import and export it again, then species, moves, EVs, IVs, nature, ability and item are the same.

### US-005: Edit the save itself (P2)
As a player, I want to change trainer info, items, Pokédex, flags and gifts.
- AC-013: Given an editor for my save, when I cancel, then nothing changes; when I confirm, then the changes survive export and reopening.
- AC-014: Given a save, then I see exactly the editors PKHeX offers for that game and revision.

### US-006: Use the special editors of each generation (P3)
As a player, I want the editors that exist only in my game.
- AC-015: Given each editor in `00-explore/inventory.md`, then every value PKHeX can edit there can be edited here.

### US-007: Search and edit in bulk (P2)
As a player, I want to search saves, encounters and gifts, and change many Pokémon at once.
- AC-016: Given batch instructions, when I run them on a box, then the same Pokémon change as in PKHeX, the number changed is shown, and one undo reverts all of them.
- AC-017: Given an encounter search result, when I pick it, then a legal Pokémon opens in the editor.

### US-008: Make it mine (P3)
As a player, I want my language, sprites and settings.
- AC-018: Given one of PKHeX's 10 languages, when I pick it, then game names and editor labels change without a restart.
- AC-019: Given a build without sprites, then every feature still works with text.

## Functional requirements
- FR-001: Every PKHeX feature operates on the full PKHeX.Core; nothing is lost in the native build.
- FR-002: Saves can be exported. Desktop can also overwrite in place, with confirmation and a backup.
- FR-003: Slot changes, editor changes and bulk changes can be undone and redone.
- FR-004: Unsaved changes are never dropped without asking.
- FR-005: All save types PKHeX opens can be opened, including memory cards and files holding several saves.
- FR-006: All Pokémon editor fields and sub-editors in the inventory are available for every format.
- FR-007: Legality results, details and suggestions are available for every Pokémon.
- FR-008: Boxes, party, daycare and other slots can be viewed, moved, copied, deleted, sorted, cleared and renamed.
- FR-009: Pokémon and Mystery Gift files can be imported and exported, one at a time or by box, with conversion between generations.
- FR-010: Showdown sets and teams can be imported and exported. Team links are fetched only when the user asks.
- FR-011: QR codes can be made and read on the device.
- FR-012: The shared save editors in the inventory work for every game that has them.
- FR-013: The generation-specific editors in the inventory work.
- FR-014: The Pokémon, encounter and Mystery Gift databases can be searched, and the box report exported.
- FR-015: The batch editor supports PKHeX's instruction syntax with a preview of how many Pokémon will change.
- FR-016: The user can choose language, theme, sprite style and the PKHeX options that apply here, and they persist.
- FR-017: Every feature works on desktop, Android and iOS, by mouse, keyboard and touch where the device has them.

## Non-functional requirements
- NFR-001: Opening a 5 MB save takes under 2 seconds, and switching boxes under 0.5 seconds, on this Mac and in the Android emulator.
- NFR-002: The app makes no network request the user did not start.
- NFR-003: A failure in one operation shows a message and leaves the open save usable and unchanged.
- NFR-004: Controls have names for screen readers, and legality is never shown by colour alone.

## Edge cases
- A save PKHeX recognises but cannot export: editing is allowed, export is disabled with an explanation.
- Data PKHeX has no name for (unknown species or items) shows its number and is kept unchanged.
- The app is stopped by Android or iOS while edits are unsaved: they are offered again at next start.

## Out of scope
- Plugins, the online QR service, update check, splash screen and cry sounds (reasons in the inventory).
- Getting saves off a console or decrypting them.
- Making this app's results differ from PKHeX's, even where PKHeX has a bug.
- App store publication and code signing.

## Open markers
None.

## Change log
<!-- Add rows with the skill's scripts/revise.sh. Keep this table as the last thing in the file. -->
| Version | Date | Level | What changed and why | Affects | Approved on |
|---|---|---|---|---|---|
| 1.0 | 2026-12-29 | initial | First version | — | 2026-12-30 |
