# Constraints: 004-feat-ui-redesign

## Must not break
- Everything that can be done today, including dragging, the keyboard, screen readers and the back gesture.
- The app without pictures (`mise run sprites` not run).
- The C functions. The JSON only gets new properties.

## Dependencies
None are added. Icons are drawn by hand, and the font is the one of the system.

## Technical limits found
- Six slots in a row on a phone of 360 dp leave about 52 dp for each.
- Pictures have 68x56 pixels, mostly empty at the edges.
- The colour of a type comes from the app, because PKHeX.Core has only names.

## Constitution rules that apply
- Game logic stays in C#: types, problems and groups come from the bridge.
- Tests come first.
- Changing a public API needs approval: this item adds properties to two answers of the bridge.
