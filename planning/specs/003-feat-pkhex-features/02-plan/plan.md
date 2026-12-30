# Plan: 003-feat-pkhex-features

- **Version:** 1.7
- **Based on spec version:** 1.0

## Approach
Keep PKHeX.Core whole in the native build and put one general call between it and Kotlin (interface option B). C# owns the open save, the Pokémon being edited, undo and all rules. Kotlin shows state and sends actions.

Build custom Compose screens where they matter most: the Pokémon editor, boxes, databases and batch editor. The fields inside the Pokémon editor and the roughly 80 save editors are described as forms in C# and shown with one renderer (editor option B), adding custom parts only where a form is not enough.

Work goes in 12 phases after the foundation. Each ends with a working app, so the project can stop or change direction after any of them.

## Why this approach
- One C function per operation would mean five declarations for each of 100+ operations, with bindings that can only be compiled for iOS in CI.
- Hand-made screens for every save editor would mean writing and maintaining about 80 layouts for uses that are mostly lists of fields.
- Keeping logic in C# puts it next to PKHeX, where it can be compared and tested without a UI.
- Default trimming is ruled out: it made the batch editor silently do nothing.

## Changes by file
| Path | Change | Requirement IDs |
|---|---|---|
| `core/PkhexBridge/PkhexBridge.csproj` | modify: keep PKHeX.Core whole; add QRCoder and ZXing.Net | FR-001, FR-011 |
| `core/PkhexBridge/Exports.cs`, `core/include/pkhex_bridge.h` | modify: the three functions in `contracts/bridge.md` | FR-001 |
| `core/PkhexBridge/Dispatcher.cs`, `Session.cs`, `Blobs.cs` | create: method table, open saves, dirty state, binary results | FR-002 to FR-005, NFR-003 |
| `core/PkhexBridge/History.cs` | create: one undo list of whole-save copies | FR-003 |
| `core/PkhexBridge/Bridge.cs`, `Models.cs` | delete: content moves into the files above and below | FR-001 |
| `core/PkhexBridge/Pokemon/` | create: editor state per format, legality, suggestions, sub-editors | FR-006, FR-007 |
| `core/PkhexBridge/Slots/` | create: boxes, party, daycare, other slots, sorting | FR-008 |
| `core/PkhexBridge/Exchange/` | create: files, conversion, Showdown, QR, box dumps | FR-009 to FR-011 |
| `core/PkhexBridge/Forms/` | create: form model, registry (which save gets which form), label lookup | FR-012, FR-016 |
| `core/PkhexBridge/Forms/Shared/`, `Forms/Gen1/` to `Forms/Gen9/` | create: one file per editor, ported from PKHeX.WinForms | FR-012, FR-013 |
| `core/PkhexBridge/Search/`, `core/PkhexBridge/Batch/` | create: databases, report, batch editor | FR-014, FR-015 |
| `core/PkhexBridge/Text/lang_*.txt` | create: PKHeX's label files at the pinned tag | FR-016 |
| `core/PkhexBridge/Sprites/SpriteName.cs` | create: ported from PKHeX.Drawing.PokeSprite | FR-016 |
| `core/PkhexBridge.Tests/`, `core/SampleSaves/` | modify: tests and in-memory saves for every game | all |
| `shared/src/*/NativeBridge*.kt`, `JnaBridge.kt` | modify: the new C interface, for the last time | FR-001, FR-017 |
| `shared/src/commonMain/.../core/` | create: typed client for the method groups | FR-001 |
| `shared/src/commonMain/.../ui/` | create: navigation, theme, field controls, dialogs; `App.kt` shrinks to wiring | FR-017, NFR-004 |
| `shared/src/commonMain/.../features/` | create: `save`, `pokemon`, `boxes`, `exchange`, `forms`, `search`, `batch`, `settings` | FR-002 to FR-016 |
| `shared/src/*/Platform*.kt` | create: overwrite and backup, clipboard, sharing, recovery file, settings storage | FR-002, FR-004, FR-010, FR-016 |
| `desktopApp/`, `androidApp/`, `iosApp/` | modify: close confirmation, keyboard shortcuts, opening files from other apps | FR-004, FR-017 |
| `mise.toml`, `core/build.gradle.kts` | modify: `sprites`, `test-data` and `parity` tasks | FR-016, FR-013 |
| `.github/workflows/build.yml` | modify: fetch sprites; run a core test in the iOS simulator | FR-017 |
| `README.md` | modify: features, sprites, credits for ported code | FR-016 |

## Data and interfaces
- Bridge: `contracts/bridge.md`.
- App storage: a settings JSON file, and a recovery copy of the edited save on mobile, deleted after export or discard. Neither leaves the device.
- Screens: desktop and tablets show the Pokémon editor beside the boxes, as PKHeX does. Phones show one at a time, with a six-column box grid and an action sheet for each slot.

## Phases
| Phase | Result | Main size driver |
|---|---|---|
| 0 Foundation | Same app on the new bridge; iOS proven in CI | Bridge and navigation |
| 1 Safe saving | Export, backup, undo, unsaved-change warnings, all save types | Data safety tests |
| 2 Pokémon editor | Edit any Pokémon, with legality suggestions | 9,000 lines of PKHeX UI code to read |
| 3 Boxes | Party, drag and drop, sorting, sprites | Desktop and touch interaction |
| 4 Import and export | Files, Showdown, QR, box dumps | Conversion messages |
| 5 Save editor basics | Forms; trainer, items, Pokédex, flags, gifts, mail, blocks | Form engine |
| 6 Gen 1-3 | Special editors | 1,850 lines to port |
| 7 Gen 4-5 | Special editors | 8,490 lines |
| 8 Gen 6-7 | Special editors | 6,160 lines |
| 9 Gen 8-9 | Special editors | 7,950 lines |
| 10 Search and bulk | Databases, report, batch editor | Search speed on phones |
| 11 Personal settings | Languages, options, shortcuts | Translating our own labels |
| 12 Final check | Everything compared with PKHeX | Review and fixes |

Phases 6 to 9 are independent of each other and of 10 and 11, so they can be reordered or dropped. After phase 5 the app covers what most people use PKHeX for.

## Test strategy
- **C# tests** cover every method and form. Each form test sets every field, commits, and reads the values back through PKHeX.Core.
- **Reopening:** where a blank save can be written and reopened (Gen 5, Brilliant Diamond), tests go through export. For other games, tests work on a blank save in memory. `mise run parity` also runs export and reopen on real saves the user puts in `testdata/`, which git ignores.
- **Native build:** the Kotlin tests call the compiled library, so trimming problems are caught. One test per method group runs there, including batch editing and the block list.
- **PKHeX's own legality test files** (`mise run test-data`, fetched at the pinned tag, not committed) check that legality results match.
- **UI tests** drive each custom screen and the form renderer on desktop. Device tests repeat the main path on Android; the workflow does so on iOS.
- **Speed and network (NFR-001, NFR-002):** timed tests on desktop and the Android emulator; only `Exchange/` may use the network, and a test checks that no other C# file does.
- **Data safety:** after every edit test, everything the edit did not target must be unchanged.

## Risks and mitigations
| Risk | Likelihood | Mitigation |
|---|---|---|
| An edit damages a save | Medium | Work on clones, never overwrite without a backup, data safety tests, export to a new file by default |
| Games whose blank saves cannot be reopened hide export bugs | High | Parity task with the user's own saves. Report which games have not been checked with a real save |
| iOS problems appear late | High until first CI run | Phase 0 does not finish until the workflow passes; the user has to push the repository |
| Editors do not fit the form model | Medium | Port three very different ones first (trainer, items, Pokédex), then freeze the model |
| A PKHeX update changes APIs | Certain over time | Version is pinned; updates are separate items; tests show what broke |
| Sprite artwork rights | Certain if published | Never committed; optional at build time; publishing with them is the user's decision |
| The app grows by about 13 MB for code, plus sprites | Certain | Accepted; ship only the sprite sets the app uses |

## Constitution check
- [x] Game logic: rules come from PKHeX.Core or are ported from PKHeX.WinForms into C#. Kotlin and Swift stay display-only.
- [x] Tests come first, and `mise run test` covers C# and Kotlin.
- Exceptions requested: none. Dependencies needing approval: QRCoder and ZXing.Net, both in C#.

## Rollback
Each phase is its own set of commits, so a phase can be reverted alone. Phase 0 is the only one others build on. The app has no server and no stored data that would need migrating.

## Change log
<!-- Add rows with the skill's scripts/revise.sh. Keep this table as the last thing in the file. -->
| Version | Date | Level | What changed and why | Affects | Approved on |
|---|---|---|---|---|---|
| 1.0 | 2026-12-29 | initial | First version | — | 2026-12-30 |
| 1.1 | 2026-12-30 | minor | Undo keeps whole-save copies instead of PKHeX's slot log, which does not restore the Pokédex; deleting from a box moved from T024 to phase 1; changes return full save information | T010, T024, bridge contract | n/a (minor) |
| 1.2 | 2026-12-30 | minor | The Pokémon editor's pages are described in C# and drawn by the same renderer as the save editors, inside its own screen, because the fields differ per format; the recovery copy includes the Pokémon being edited; storing keeps edited PP, status and other-trainer details that PKHeX would reset | T013 to T023, bridge contract | n/a (minor) |
| 1.3 | 2026-12-30 | minor | Boxes, party and other places share one screen; editing daycare details moves to phase 5; wallpapers are chosen by name; the party keeps one Pokémon that is not an egg; the workflow includes pictures only when ticked | T025, T027 to T029, phase 5, bridge contract | n/a (minor) |
| 1.4 | 2026-12-30 | minor | Importing always shows a list before anything changes; exported boxes are one .zip on phones and a .zip or a folder on desktop; encrypted Pokémon files can be imported but are exported decrypted; file names follow PKHeX's default pattern only; the native self-check covers importing, QR codes and archives | T031 to T036, bridge contract | n/a (minor) |
| 1.5 | 2026-12-30 | minor | Save editors: one screen for all, which covers the rest of the app while open; list pages with search and a limit instead of paging; daycare details are an editor of their own; fields 'time' and 'page', file actions; form methods page, import and export | T037 to T043, bridge contract | n/a (minor) |
| 1.6 | 2026-12-30 | minor | Editors for generations 1 to 3: event reset is part of the event flags editor; sample saves for Red and Emerald | T044 to T046 | n/a (minor) |
| 1.7 | 2026-12-30 | minor | Editors for generations 4 and 5 and Battle Revolution: the form model gets pictures that can be tapped and pictures imported with their colours, for maps, drawings and C-Gear skins; Pokédex editors share a base with a page per species; sample saves for Platinum, HeartGold and SoulSilver, Black and Battle Revolution | T047 to T052, bridge contract | n/a (minor) |
