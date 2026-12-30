# Options: 003-feat-pkhex-features

## How the UI talks to the core
### Option A: one C function per operation (today)
- Pros: explicit and typed.
- Cons: every operation is declared five times (C#, header, JNA, cinterop, Kotlin). There will be well over a hundred.

### Option B: one general call that takes a method name and JSON
- Pros: the C interface stops changing; a feature is one C# handler and one Kotlin call.
- Cons: mistakes in names or fields show up in tests, not at compile time.

## How the save editors are built
### Option A: a hand-made Compose screen for each of about 80 editors
- Pros: each can be laid out ideally.
- Cons: the largest amount of code, repeated on every PKHeX update.

### Option B: C# describes each editor as a form; one Compose renderer shows any form
- Pros: most editors need no Kotlin; logic sits in C# next to PKHeX and is tested there; works on phones automatically.
- Cons: the look is uniform; maps, grids and previews still need custom parts.

### Option C: run PKHeX's own screens
- Not possible: Windows Forms exists only on Windows.

## Artwork
### Option A: none, text only
### Option B: commit PKHeX's images to this repository
### Option C: download them from the PKHeX repository when building; the app falls back to text without them
