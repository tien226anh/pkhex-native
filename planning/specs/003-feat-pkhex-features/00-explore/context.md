# Context: 003-feat-pkhex-features

## Problem as understood
The app is a read-only viewer. The user asked for a plan to implement all PKHeX features. "All" is taken as everything the PKHeX Windows app does at version 26.12.02, the version this project pins. `inventory.md` lists every screen and the phase that covers it.

Paths starting with `PKHeX.` refer to https://github.com/kwsch/PKHeX at tag 26.12.02. Other paths are in pkhex-native.

## Relevant code
| Path | What it does | Why it matters here |
|---|---|---|
| `core/PkhexBridge/Bridge.cs` | Opens a save, lists a box, closes | Grows into the full API |
| `core/PkhexBridge/Exports.cs`, `core/include/pkhex_bridge.h` | Four C functions | Today each new feature would need a new C function, JNA binding and cinterop binding |
| `core/PkhexBridge/PkhexBridge.csproj` | NativeAOT build with default trimming | Default trimming breaks some PKHeX features (below) |
| `shared/src/commonMain/kotlin/app/pkhexnative/App.kt` | The whole UI, 183 lines | Has no navigation; needs splitting by feature |
| `PKHeX.Core/Editing/Saves/Slots/SlotEditor.cs`, `SlotChangelog.cs` | Set, delete, swap, clone, undo and redo for slots | Reusable as is. Undo covers slots only, not other save data |
| `PKHeX.Core/Editing/Saves/BoxManip/` | Sort, clear and modify boxes | Reusable as is |
| `PKHeX.Core/Editing/Bulk/` | Batch editor | Reusable, but uses reflection |
| `PKHeX.Core/Saves/SaveFile.cs:33,45` | `Clone()` and `Write()` | Basis for cancel and export |
| `PKHeX.WinForms/Controls/SAV Editor/SAVEditor.cs:1326-1371` | Decides which editors each save gets | Source for the same rules here |
| `PKHeX.WinForms/Resources/text/lang_*.txt` | Labels in 10 languages, 3,480 lines in English | Reusable for our labels |
| `PKHeX.Drawing.PokeSprite/Util/SpriteName.cs` | Maps a Pokémon to its sprite file; depends only on PKHeX.Core | Reusable; the images are not on NuGet |

## Current behavior
Opening, box browsing and legality work on macOS and Android (002, verified on an API 37 emulator on 2026-12-29). iOS has not been compiled yet.

## Findings from experiments
Run in a temporary directory, not kept.

| Check | Normal .NET | NativeAOT, default trimming | NativeAOT, PKHeX.Core kept whole |
|---|---|---|---|
| Batch editor changes IV, level and trainer name | Works | **Changes nothing and reports no error** | Works |
| Block editor list for Black 2 | 35 blocks | **0 blocks** | 35 blocks |
| Sword block names | 379 of 877 | 379 of 877 | 379 of 877 |
| Ribbon list, Showdown text, French names | Work | Work | Work |
| Test program size | n/a | 21.7 MB | 34.7 MB |

## How much is not in PKHeX.Core
The Windows app holds logic of its own. Hand-written code, excluding generated layout files:

| Area | Lines |
|---|---|
| Save editors, all generations | 29,094 |
| Pokémon editor and its sub-editors | 9,012 |
| Boxes, party, slots, drag and drop | 4,695 |
| Databases, reports, box export and other top-level screens | 3,202 |
| Main window and settings | 1,795 |

Much of this moves values between fields and the save, but some is real logic, such as limits, side effects and bulk actions. It must be read and ported screen by screen.

## Existing patterns to follow
- C# returns results, never throws across the boundary (`Bridge.Run`).
- PKHeX's own dialogs edit a clone and copy it back on OK (`CopyChangesFrom`, used by 68 WinForms files).
- Tests use saves generated in `core/SampleSaves`.

## Tests that cover this area
12 C# tests, 7 Kotlin tests and 2 Android device tests. Gap: only blank Gen 5 and Brilliant Diamond saves can be written and reopened. Blank saves of other games cannot (002), so they need another approach.
