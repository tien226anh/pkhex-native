# Context: 004-feat-ui-redesign

## Problem as understood
The app works but is ugly and hard to use. The user wants the look and the handling improved before phase 8 of item 003 adds more editors on top of it.

## Relevant code
| Path | What it does | Why it matters here |
|---|---|---|
| `shared/src/commonMain/kotlin/app/pkhexnative/ui/Theme.kt:9` | Material's default colours, nothing else | There is no look of our own |
| `shared/src/commonMain/kotlin/app/pkhexnative/ui/Navigation.kt` | Rail or bottom bar with "Boxes" and "Save" | Frame of every screen |
| `shared/src/commonMain/kotlin/app/pkhexnative/ui/Form.kt`, `ui/Fields.kt` | Draw every form, of Pokémon and of about 50 save editors | One change here reaches all editors |
| `shared/src/commonMain/kotlin/app/pkhexnative/features/boxes/` | Boxes, slots, menus, dragging | The first screen |
| `shared/src/commonMain/kotlin/app/pkhexnative/features/pokemon/PokemonEditor.kt` | Header, tabs and form of a Pokémon | The most used screen |
| `shared/src/commonMain/kotlin/app/pkhexnative/features/save/SaveScreen.kt` | Export, list of editors, facts about the save | Where users look for everything else |
| `core/PkhexBridge/Pokemon/PokemonMethods.cs:16`, `Forms/FormMethods.cs:8` | What the app is told about a Pokémon and about an editor | Lacks types, picture, groups |

## Current behavior
From the screenshots of the UI tests, at 390x760 and 1000x700:
1. Every surface is near-black with purple, and every element is the same outlined box, so nothing stands out.
2. Pokémon are small, and their names are cut off ("Bulbas..."). An illegal one is a red block. The editor shows no picture at all.
3. Every field takes a whole line. The first tab of a Pokémon needs about three screens on a phone.
4. The "Save" screen has up to 14 equal buttons in no order. Export, which every user needs, is only there.
5. Holding a Pokémon on a phone shows its legality report first and the actions below it.
6. Dialogs and editors show all actions at once: 24 buttons in "Sort and change", 9 below the items.
7. A choice looks the same as a text field, without a sign that it opens a list.

## Existing patterns to follow
- C# describes forms, Kotlin draws them. Fields have a kind, not a layout.
- Icons are drawn in `ui/Icons.kt`, because an icon library would be a new dependency.
- Pictures are optional: `Sprite` has a `missing` slot.

## Tests that cover this area
`AppContentTest` (12), `BoxScreenTest` (10), `ExchangeScreenTest` (5) and `SaveEditorScreenTest` (17) use texts and descriptions on screen and make screenshots. `OnDeviceTest` runs on Android.
