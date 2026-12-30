# Constraints: 003-feat-pkhex-features

## Must not break
- Opening a save never changes the original file by itself (002, FR-006).
- macOS, Android and the mise tasks keep working after every phase.

## Dependencies
- PKHeX.Core 26.12.2 from NuGet, unmodified.
- Logic ported from PKHeX.WinForms and `SpriteName.cs` is GPL-3.0-or-later, the same licence as this project. Ported files name their origin.

## Technical limits found
- PKHeX.Core must be excluded from trimming (experiment in `context.md`). Expect about 13 MB more per platform.
- PKHeX keeps the active trainer in static state (`ParseSettings`), so calls stay serialised as they are now.
- NativeAOT cannot load plugins or compile code at run time.
- Mobile apps get a one-time grant to a picked file, not a path. Overwriting in place is reliable only on desktop.
- The phone layout shows two box columns, too few for a 30-slot box (emulator screenshot, 2026-12-29).
- PKHeX's images show Nintendo characters. The repository's GPL cannot grant rights to that artwork.
- iOS can only be checked through the GitHub workflow.

## Constitution rules that apply
- Game logic comes from PKHeX.Core; Kotlin and Swift only display it.
- Tests come before the code they cover. `mise run test` must pass.
- New dependencies need approval.
