# Progress: 003-feat-pkhex-features

<!-- Append an entry at the end of each working session. -->

## Log
| Date | Tasks completed | Notes |
|---|---|---|

## Deviations from the plan
| Task | What changed | Why | Spec or plan updated? |
|---|---|---|---|

## Follow-ups found (out of scope)
-

## 2026-12-30: Phase 0

**Done:** T001 to T004. T005 is written but not run, because it needs the repository on GitHub.

**Evidence**
- `mise run test`: 20 C# and 14 Kotlin tests pass. `mise run test-android`: 2 pass on an API 37 emulator.
- T001: before the fix the compiled library listed 0 blocks for Black 2; with PKHeX.Core kept whole it lists 35. The macOS library grew from 23.7 MB to 35.7 MB and the debug APK from 36.8 MB to 50.5 MB.
- T004: checked in screenshots at 1000x700 and 390x760, and on the emulator with the real file picker and system back button.
- T005: actionlint and a Swift syntax check pass. The Kotlin iOS code has not been compiled.

**Details that differ from the plan (minor)**
- `core.check` and `core.echo` were added, so each platform's tests can detect an incomplete build. The Kotlin `selfCheck` runs them in the desktop tests, the Android tests and the iOS app (`--self-check`).
- T001 was finished after T002 and T003, because its test needed the new interface.
- Save and slot methods live in `SaveMethods.cs` and `Slots/SlotMethods.cs`; shared types are in `Protocol.cs`.
- The `navigationevent-compose` module is now declared directly. Compose already included it at the same version.

**Found on the way**
- On phones, "Illegal" was cut off for shiny Pokémon. Fixed, with a test.

**Next:** T005 once the repository is on GitHub, then phase 1. Phases 1 to 4 do not have to wait for T005.

## 2026-12-30: Phase 1

**Done:** T006, T008, T010, T011, T012. T007 and T009 work on desktop and Android but stay open, because the iOS code has not been compiled (T005).

**Evidence**
- `mise run test`: 171 C# and 27 Kotlin tests pass. `mise run test-android` passes on an API 37 emulator. `mise run build-desktop` passes.
- AC-001, AC-002: `SaveSafetyTests` checks export, undo and redo for a synthetic save of every supported type. With PKHeX's plain `Clone()` instead of `History.Copy`, tests fail for LeafGreen, Colosseum and both Stadium games, so they do detect lost data.
- AC-003: `asksBeforeLosingChanges`; closing a real desktop window with unsaved changes was driven by a temporary program: it asked, stayed open on Cancel and closed on Discard. Cmd+Q was not tried; it relies on Java's `CLOSE_ALL_WINDOWS`, which closes windows the same way.
- AC-004: `overwritingAsksAndKeepsABackup`, `aFailedOverwriteLeavesTheOriginal`, `exportingOverAFileKeepsABackup`.
- Recovery and export were tried on the emulator with the system dialogs: open, delete, force stop, restore, export.

**Details that differ from the plan (minor, plan 1.1)**
- Undo keeps copies of the whole save instead of using PKHeX's slot log. Storing a Pokémon also updates the Pokédex, and PKHeX's undo leaves that behind, so it is not exact. Memory is limited to about 96 MB of copies, with at least 5 and at most 100 steps.
- `slots.delete` was moved forward from T024, so that undo, warnings and recovery act on a real edit.
- Methods that change a save return full save information instead of a `changed` object.

**Found on the way**
- PKHeX's `Clone()` loses the version of FireRed and LeafGreen saves, unwritten box changes in Stadium, and the Strategy Memo in Colosseum. `History.Copy` works around all three.
- Android names a second copy `game.dsv (1)`. The bridge ignores that number, so the emulator footer is kept.
- PKHeX picks some values at random when storing a Pokémon (generation 6 memories, the gender shown in Scarlet and Violet's Pokédex). Tests that compare files have to avoid them.
- The box that the game itself opens is not changed by looking at boxes in the app.

**Not tested:** saves from real games. All test files are synthetic.

**For phase 2 (T013):** a Pikachu stored in a Japanese Stadium save reads back as species 112.

**Next:** phase 2.

## 2026-12-30: Phase 2

**Done:** T013 to T023, on branch `feat/safe-saving`.

**Evidence**
- `mise run test`: 340 C# and 36 Kotlin tests pass. `mise run test-android` passes on an API 37 emulator. `mise run build-desktop` passes.
- AC-005: `Every_field_can_be_changed_and_stays_changed_in_the_save` changes the fields of every page in all 31 save types with boxes, stores and reloads (of ribbons and records, the first and last three). `Changes_are_in_the_exported_file_and_nothing_else_is` exports and reopens one game per format.
- AC-006: `Every_problem_that_PKHeX_finds_is_listed`, `Suggestions_remove_problems`, `The_suggested_moves_are_the_ones_that_are_applied`, and `suggestionsAreAppliedAfterAsking` in the UI.
- AC-007: `Fields_that_a_game_lacks_are_not_shown`.
- T020: the editor agrees with 155 legal and 52 illegal files from PKHeX's tests. Messages about the save's trainer are ignored for the legal ones, because the files come from other saves. Japanese generation 1 and 2 files are skipped.
- FR-004: `unfinishedEditsAreNotLostWithoutAsking`, `exportingOffersToIncludeTheEditedPokemon`, `unfinishedEditsSurviveTheAppBeingClosed`.
- Screenshots of every page at 390x760 for Black 2 and Brilliant Diamond. An edit was also made by hand on the emulator.

**Details that differ from the plan (minor, plan 1.2)**
- The editor's fields are described in C# and drawn by one renderer, inside a Compose screen of its own.
- PKHeX heals a Pokémon when it is boxed and, from generation 6 on, makes the save's trainer its latest trainer. The editor keeps the edited PP, status and trainer details instead.
- Bytes that PKHeX reads as a sign of encryption cannot be edited, because the Pokémon would become unreadable.
- The walking mood of generation 4 is left out: the game clears it in boxes. It belongs to party editing (T025).
- C# tests run one at a time, because PKHeX keeps settings in static fields.

**Found on the way**
- PKHeX 26.12.2 writes boxes of Japanese Stadium saves in the wrong layout, which garbles the Pokémon and the next slot. This was the species 112 from phase 1, and deleting had the same problem. `SlotMethods.Write` works around it.
- PKHeX's move, relearn and ball suggestions are partly random. The editor keeps the ones it showed until the Pokémon changes.

**Not tested:** saves from real games, and anything on iOS.

**Next:** phase 3 (boxes and party).

## 2026-12-30: Phase 3

**Done:** T024 to T030, on branch `feat/safe-saving`, commit `3647f82`.

**Evidence**
- `mise run test`: 640 C# and 51 Kotlin tests pass. `mise run build-desktop` passes. `mise run test-android` passes on an API 37 emulator, where a long press and a move to another box were also done by hand.
- AC-008: `Moving_loses_nothing_and_can_be_undone` for all 31 save types; `draggingTradesPlacesAndUndoRestoresBoth` with a simulated mouse.
- AC-009: `Locked_slots_stay_as_they_are` and `Battle_teams_follow_their_Pokemon` for six save types with teams; `aRefusedMoveSaysWhy` shows a reason in the UI (for an empty party).
- AC-010: `aPhoneShowsSixSlotsInARow` at 390 dp; also seen at 320 dp on the emulator.
- NFR-001: reading a full box takes under 1 ms in the native library on this Mac. Not measured on a phone.
- Sprites: `Every_Pokemon_has_a_picture`. The tests also pass in a build without pictures.
- Size with pictures (14 MB): desktop app 142 MB, debug APK 56 MB.

**Details that differ from the plan (minor, plan 1.3)**
- Boxes, party and other places are one screen, not several.
- Editing daycare details (seed, egg) moves to phase 5. They are shown now.
- Wallpapers are chosen by name, without pictures.
- The party always keeps one Pokémon that is not an egg. PKHeX allows less.
- The GitHub workflow only includes pictures when that is ticked, because the results can be shared.

**Bug from phases 1 and 2, fixed**
- In generations 1 and 2, Stadium and Let's Go, boxes have no gaps. After a deletion the app still showed the gap, so the next deletion in that box could hit the wrong Pokémon. `History.Settle` closes gaps at once.
- Status in generation 2 boxes and spirit and mood of most Let's Go Pokémon could be edited, but the game does not keep them. They are now left out or locked.

**PKHeX 26.12.2 problems that the bridge works around**
- Generation 1, if the player has never changed boxes: Pokémon in other boxes are dropped unless the first slot is filled, and the last Pokémon of the current box cannot be deleted (`History.Settle`).
- `SaveFile.MoveBox` loses a box; `SwapBox` mixes up boxes in Pokémon Box Ruby and Sapphire.
- Battle teams of Sword/Shield, Scarlet/Violet and Legends: Z-A do not follow Pokémon that trade places.
- Clearing and changing boxes writes Japanese Stadium saves wrongly.

**Not tested:** saves from real games; dragging with a real mouse; anything on iOS, including the pictures, which `iosApp/build.sh` copies into the app.

**Next:** phase 4.

## 2026-12-30: Phase 4

**Done:** T031 to T036, on branch `feat/safe-saving`, commit `ab118d9`.

**Evidence**
- `mise run test`: 836 C# and 70 Kotlin tests pass. `mise run build-desktop` and `build-android` pass. `mise run test-android` passes on an API 37 emulator; its self-check now includes importing, QR codes and archives.
- AC-011: `Pokemon_from_other_games_are_converted_or_there_is_a_reason` puts 157 real files into all 31 save types.
- AC-012: the Showdown tests in `ExchangeTests`; `aShowdownSetSurvivesTheWayInAndOut` through the app's state.
- T034: `aTeamLinkIsOnlyOpenedAfterAsking`; downloading is tested against a local server (`DownloadTest`), not the real sites.
- T035: `aQrCodeIsReadFromAPhoto` reads a turned code from a generated 12 megapixel JPEG.
- T036: by hand on the emulator: a save opened from the Files app, a QR code exported and shared back into the app. On desktop: a synthetic drop event opened a save in the built app.

**Details that differ from the plan (minor, plan 1.4)**
- An import always shows a list first. A single Pokémon for a chosen slot opens in the editor instead.
- Boxes are exported as one .zip on phones; on desktop also into a folder, where existing files are never replaced.
- Encrypted files (.ek*) can be imported, but exports are always decrypted.
- File names follow PKHeX's default pattern; its other patterns are left out.
- Imported Showdown sets are not made legal. The list and the editor say when one is illegal.
- Generation 1 and 2 stat experience is rounded in Showdown sets, because the format has no room for it.

**Bug from phase 3, fixed**
- The preview of a Pokémon under the mouse stayed on top of dialogs that were opened with a right click.

**PKHeX 26.12.2 problems that the bridge works around**
- Importing a team or battle video in the Windows app checks that the Pokémon can be converted, but writes the unconverted ones.
- Encrypted generation 5 data (QR codes, .ek5) is taken for generation 4 and garbled.
- Showdown texts stop at the first unknown set without a message, and applying a set turns low IVs into Hyper Training.
- Japanese Stadium box data cannot be written.

**Not tested:** real team links; a photo from a real camera; dropping with a real mouse; anything on iOS, including the new download, clipboard and opening of files, which have not been compiled.

**Next:** phase 5.

## 2026-12-30: Phase 5

**Done:** T037 to T043, on branch `feat/safe-saving`, commit `52e63ab`, together with these planning files, which moved into the repository.

**Evidence**
- `mise run test`: 998 C# and 81 Kotlin tests pass. `mise run build-desktop` and `build-android` pass. `mise run test-android` passes on an API 37 emulator; the self-check there now includes a save editor and the block properties that PKHeX finds through reflection.
- AC-013: `Every_field_can_be_changed_and_stays_changed_in_the_file` changes every field on every tab, and on up to four of the pages that each tab links to, for all save types, exports, opens the file again and compares. `Every_action_works_and_cancelling_changes_nothing` compares the exported bytes. Block data is only checked for changing without errors (`Block_data_can_be_changed`), except for one block per kind.
- AC-014: `Every_save_offers_the_editors_of_PKHeX` for all save types against a list written by hand from `SAVEditor.cs`, `Raids_depend_on_the_revision` and `Some_editors_depend_on_the_version`. This covers which editors are offered. Those the app does not have yet are listed as such on the Save screen until phases 6 to 9.
- UI: `SaveEditorScreenTest`, with screenshots at 390x760 and 1000x700. By hand on the emulator: Chatter with its sound and the system's back button.

**Now available:** trainer info (generations 1 to 5), items (all), Pokédex (generations 1 to 3), event flags (generations 2 to 7, without Let's Go), Mystery Gifts, gift ribbons, mailbox, daycare details, Chatter and block data. The form model is frozen.

**Details that differ from the plan (minor, plan 1.5)**
- An open editor covers the whole window, so nothing else can change the save meanwhile.
- Long lists have a search and "Show more" instead of pages.
- Daycare is an editor only where there are details to edit. The egg can be changed; PKHeX only shows it.
- Items are listed without empty places, with "Add an item". Trainer gender is hidden in Gold and Silver, which do not have it.
- Legends: Z-A drops the marks of items the player does not have, so those are locked.
- The Omega Ruby/Alpha Sapphire demo uses the full game's names for event flags, which is not verified.

**PKHeX 26.12.2 problems that the bridge avoids**
- Mailbox: swapping mail of generation 2 and 3 does nothing, saving generation 3 mail converts its Pokémon picture twice, and unticking "user entered" in generation 2 has no effect.
- Mystery Gifts: deleting a gift in HeartGold/SoulSilver can move the Lock Capsule out of its place.
- Clearing the received flags of Let's Go wipes the gift records instead; the app changes the flags one by one.

**Also changed:** the sample Black 2 save had random Mystery Gifts, because its empty gift area was not encrypted.

**Not tested:** saves from real games; sound on iOS and everything else there, which has not been compiled.

**Next:** phase 6.

## 2026-12-30: Phase 6

**Done:** T044 to T046, on branch `feat/safe-saving`, commit `84657c6`. No editor of generations 1 to 3 is missing now, except the parts for Colosseum and XD that PKHeX does not have either.

**Evidence**
- `mise run test`: 1024 C# and 85 Kotlin tests pass. `mise run build-desktop` and `build-android` pass. `mise run test-android` passes on an API 37 emulator.
- AC-013: the generic tests from phase 5 now also follow links of linked pages, and cover all new editors for every save type. `Gen13FormTests` covers what they cannot see, such as gaps, limits and neighbouring data.
- AC-015 for generations 1 to 3: compared by reading each editor's source in PKHeX.WinForms.
- `everyPageOfTheOldGamesOpens` opens every tab of the new editors, and up to three pages that each one links to, in the compiled library.
- UI: screenshots at 390x760. By hand on the emulator with the Emerald sample: records and decorations.
- The exported wallpaper is a PNG that macOS reads.

**Details that differ from PKHeX**
- Event reset is the Event Flags editor of generation 1. Encounters can also be switched to "gone".
- A new Pokémon in the Hall of Fame gets the name of its species, and trainer IDs in generation 3.
- Deleting a team in generation 1 also lowers the number of victories, because the game shows that many teams.
- The Old Sea Map is a separate button in saves from outside Japan, with a question first.
- The records list all values at once, with a search.

**PKHeX 26.12.2 problems that the bridge avoids**
- Paintings: switching one off clears 160 bytes instead of 32, which are the paintings after it and a part of the Daycare. This also happens when the editor is confirmed while it shows a painting that is off, which is how it opens.
- Hall of Fame of generation 1: adding a team to a full list sets the number of victories back to 50.
- Minigames: high scores above 65535 are cut off when they are read and written.
- Tickets: the check for free space refuses the last free place.
- Clock: the berry fix leaves a day below zero as it is.

**Not tested:** saves from real games; anything on iOS.

**Next:** phase 7.

## 2026-12-30: Phase 7

**Done:** T047 to T052, on branch `feat/safe-saving`. No editor of generations 4 and 5 or of Battle Revolution is missing now.

**Evidence**
- `mise run test`: 1048 C# and 89 Kotlin tests pass. `mise run build-desktop` and `build-android` pass. `mise run test-android` passes on an API 37 emulator.
- AC-013: the generic tests cover all new editors for every save type. `Gen45FormTests` covers what they cannot see: neighbouring data, limits, encrypted parts after reading, C-Gear skins between both pairs of games, battle videos, Join Avenue shops, and the party and passes of Battle Revolution.
- AC-015 for generations 4 and 5: compared by reading each editor's source in PKHeX.WinForms.
- `everyPageOfTheOldGamesOpens` opens every tab of the editors for Platinum, SoulSilver, Black, Black 2 and Battle Revolution in the compiled library, and up to three pages that each one links to.
- UI: `SaveEditorScreenTest` draws on the Dot Artist, puts an object on a Safari Zone map, opens a Pokédex page and imports a C-Gear skin from a picture. Screenshots of 27 pages at 390x760 were looked at. By hand on the emulator with the Platinum sample: drawing on the Dot Artist and applying it.

**Details that differ from PKHeX (minor, plan 1.7)**
- The form model has pictures that can be tapped, and pictures imported with their colours. The app needed code for both, so "without changes in Kotlin" holds again from now on.
- Unity Tower and Geonet are one editor in generation 5. Pokédex, Medals and Entree Forest have a page for each entry.
- A Battle Pass takes its Pokémon from the party or a box, by a list. A first empty place is the only one that can be filled, because the game expects no gaps.
- Months and days of birth in Battle Revolution have at most three characters, which is what PKHeX.Core can store.

**PKHeX 26.12.2 problems that the bridge avoids**
- Pokédex: the version of the Pokédex in HeartGold and SoulSilver is never read or written. Lists of forms are written too short. In generation 5 the Korean language is never set, and the check for the shiny form shown is wrong.
- Battle Castle: writing a rank clears the next one, and the last one clears a record.
- Dot Artist: an imported picture is mixed with the old one.
- Safari Zone: saving sorts the objects anew.
- Battle Subway: two flags are mixed up. The last Funfest Mission is not unlocked with the others.
- Join Avenue: the kind, level and variant of a shop are read differently than they are written.
- Battle videos of generation 5: the teams are read from the place of the trainer names.
- C-Gear: the number of squares is miscounted by one.
- Battle Revolution: country and region are written into the Pokémon of the party. Adding a Pokémon to a Battle Pass fails.

**Found by the new tests in our own code:** importing a battle video of generation 4 replaced the key by which the save finds it, so the video would have disappeared. Fixed before any release.

**Also changed:** sample saves of generation 4 are recognised without asking, and the Entree Forest in those of generation 5 is empty. Titles of narrow columns get smaller instead of being cut off.

**Not tested:** saves from real games; anything on iOS.

**Next:** phase 8.
