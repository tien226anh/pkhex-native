# PKHeX Native

Browse and edit Pokémon save files on desktop, Android and iOS. [PKHeX.Core](https://github.com/kwsch/PKHeX) does all
the save parsing and legality checking; the interface is Compose Multiplatform. It can move and edit the Pokémon in your
boxes and party, with suggestions for what PKHeX finds illegal, and import and export them. It can also edit items, event
flags, Mystery Gifts and more, but not yet everything that PKHeX can.

Changes only reach a file when you export. On desktop, a file that is replaced is copied first, to the `backups`
folder in the app's data folder. On phones, unsaved changes are kept if the system closes the app.

A tap on a Pokémon opens its card, which shows it as a whole and is where you change it. Every change is stored at once in
the open save and can be undone, one by one. Move and Copy ask for the new slot. With a mouse you can also drag: two
Pokémon trade places, Shift copies, and Alt replaces the other one. Right click, or press and hold on a touch screen,
shows all actions of a slot. The menu of the box moves the party above or below it.

If PKHeX finds a Pokémon illegal, its card names the first problem and has a button **Fix**. It looks for the legal version
that keeps the most, for up to 5 seconds, and shows what would change before it does anything. It cannot fix a Pokémon
that needs a tracker of Pokémon HOME, because only HOME gives those out.

Pokémon come in and go out as files, Showdown sets, QR codes and whole boxes, from the menu of a slot or box. Pokémon
from older games are converted where the games allow it. You can also drop files on the desktop window, or open them from
another app on a phone. QR codes are read on the device. The app only goes online for a link to a team, after asking.

The other parts of a save have their own editors: in the list on the left, or under **More** in a narrow window. What the app
still lacks for that game is listed under **More** or **This file**.

## Get started

Install [mise](https://mise.jdx.dev), then:

    mise trust && mise install
    mise run test
    mise run desktop

`mise run sprites` downloads the pictures of Pokémon and items (14 MB) from PKHeX's repository. Builds after that
include them, and without them the app shows text. They are Nintendo's artwork, so they are not in this repository.

`mise run test-data` downloads PKHeX's own legality test files, and `mise run test` then compares the editor with them.

`mise run samples` writes sample saves to `core/out/samples` if you have none to open.

## Build

| Platform | Command | Needs |
|---|---|---|
| Desktop | `mise run build-desktop` | Builds for the system it runs on. macOS: Xcode command line tools. Linux: `clang` and `zlib1g-dev`. Windows: Visual Studio C++ build tools. |
| Android | `mise run setup-android` once, then `mise run build-android` | Any desktop system. The APK is for 64-bit ARM. |
| iOS | `mise run build-ios` | A Mac with full Xcode. |

To build without a local setup, open **Actions > Build > Run workflow** on GitHub and tick the platforms. It never
runs by itself. Pictures are only included if you tick that too. The iOS result is a simulator app and an unsigned IPA; an iPhone only accepts it once it is signed.

For an Android emulator, run `mise run setup-emulator`, `mise run emulator`, and then `mise run android` or
`mise run test-android`.

`mise run undo-setup` deletes the virtual device and the Android packages that the two setup tasks installed.

## How it fits together

    core/PkhexBridge    C# wrapper around PKHeX.Core, compiled to a native library with NativeAOT
      Slots             Boxes, party and other places: showing, moving, sorting
      Pokemon           The Pokémon editor. It describes pages of fields, and the app draws them
      Forms             The editors for other parts of a save, in the same form. `SaveEditors.cs` lists them
      Exchange          Importing and exporting files, Showdown sets, QR codes and box data
    core/include        The C interface it exposes
    shared              Kotlin: the interface to the library, app state and the whole UI
    desktopApp          Desktop window
    androidApp          Android activity
    iosApp              Swift host for the shared UI
    planning            Specification, plan, tasks and progress

Desktop and Android call the library through JNA, iOS through Kotlin/Native. All of them use one C function,
`pkx_call`, which takes a method name and JSON. To add a feature, add a method to a `*Methods.cs` file in
`core/PkhexBridge` and its types to `BridgeJson`, then a matching extension function in `shared/.../core`. The C
interface stays as it is. A new field for Pokémon only needs a line in one of the `PokemonEditor.*.cs` files. A new save editor is a class
like those in `Forms/Shared` and its line in `SaveEditors.cs`; the app draws it without changes in Kotlin.

PKHeX.Core finds some properties by name, so it is excluded from trimming. `core.check` tests that on every platform.

When starting Gradle from an IDE, launch the IDE from a shell where mise is active so that it finds `dotnet`.

## Licence

GPL-3.0-or-later, as PKHeX.Core requires. Some code follows PKHeX's Windows app, for example the lists of wallpapers and
the names of the pictures; comments say where. QR codes use [QRCoder](https://github.com/Shane32/QRCoder) (MIT) and
[ZXing.Net](https://github.com/micjahn/ZXing.Net) (Apache-2.0). Not affiliated with Nintendo, The Pokémon Company or PKHeX.
