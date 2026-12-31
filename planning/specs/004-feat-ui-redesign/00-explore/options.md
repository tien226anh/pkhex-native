# Options: 004-feat-ui-redesign

## Option A: only a new theme
- Approach: colours, shapes and type in `Theme.kt`.
- Pros: small, no risk.
- Cons: fixes the look but not the handling. The long forms and the wall of buttons stay.
- Rough size: 1 task.

## Option B: theme, shared parts and the main screens
- Approach: a theme, a new way to draw forms, and new layouts for boxes, a Pokémon and the save. Editors change through the shared parts.
- Pros: fixes every problem found. All editors, also those of phases 8 and 9, get better at once.
- Cons: many UI tests have to follow.
- Rough size: about 14 tasks.

## Option C: a screen made by hand for each editor
- Approach: as B, and a special layout for every save editor.
- Pros: the best result for each.
- Cons: more than 50 layouts, against the approach of item 003.
- Rough size: several times B.
