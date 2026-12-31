# Bridge contract

## C interface
Replaces the four current functions. It should not need to change again.

```c
/* Runs one method. json is its arguments; data is optional binary input, copied. */
char *pkx_call(const char *method, const char *json, const uint8_t *data, int32_t length);

/* Takes binary output announced by a result as {"blob": id, "length": n}. Each blob can be taken once. */
int32_t pkx_take_blob(int32_t blob, uint8_t *buffer, int32_t capacity);

void pkx_free(char *text);
```

Results stay `{"ok": ...}` or `{"error": {"code", "message"}}`. Every method
that changes a save returns the same full save information as `save.info`, including `currentBox`, `canUndo`, `canRedo`
and `dirty`, and the UI then reloads the box it shows.

`save.open` returns `{"save": ...}`, or `{"question": {"text", "options"}}` when the user has to choose; call it again
with the chosen option's id as `choice`.

## Method groups
| Group | Examples |
|---|---|
| `save.*` | `open`, `info`, `export`, `close`, `undo`, `redo`, `editors` |
| `slots.*` | `box`, `groups`, `preview`, `move`, `delete` |
| `boxes.*` | `layout`, `set`, `move`, `run` |
| `pokemon.*` | `load`, `page`, `set`, `action`, `legalMoves`, `store`, `close`, `import`, `export` |
| `form.*` | `open`, `page`, `set`, `action`, `import`, `export`, `commit`, `cancel` |
| `list.*` | `get` with a list name such as `species`, `moves`, `items` or `locations:V:C:E`, filtered for the open save |
| `search.*`, `batch.*` | `encounters`, `gifts`, `pokemon`, `preview`, `run` |

`pokemon.set` and `form.set` return the whole refreshed state, because one change can affect other fields.

## Slots and boxes
A slot is `{"area", "group", "slot"}`, counted from 0. The areas are `box`, `party`, `daycare`, `other` and `team`; the
group is the box, daycare or team. `slots.groups` returns every place outside the boxes. A slot says whether it is
`editable`; Pokémon in other slots can only be copied. `slots.move` makes two Pokémon trade places, or copies or
overwrites, and returns `{"save", "at"}`, because some games close gaps. Changes the game does not allow fail with
`slot_locked`, `empty_party` or `move_failed` and a reason to show. `boxes.run` sorts, changes or deletes in one box or
all, and returns how many Pokémon it was about.

## Import and export
Importing fills a list that belongs to the save and changes nothing yet. `import.file` (with the file as data),
`import.text` (Showdown sets) and `import.picture` (one brightness byte per pixel) add to it and return
`{"items": [{"source", "pokemon", "problem", "notes"}], "boxes"}`: a Pokémon that fits the open game, or the reason why it
does not. `boxes` is set if the list is the data of 1 or all boxes. `import.store` puts the list in the boxes as one undo
step, with `mode` `empty`, `clear` or `exact`, and returns `{"save", "count", "skipped"}`. `import.edit` opens one item in
the editor, `import.clear` forgets the list. `import.link` returns the address behind a team link and `import.reply` reads
the site's answer; the app downloads it, after asking. `pokemon.import` applies a Showdown set to the Pokémon in the editor.

`export.pokemon`, `export.showdown` and `export.qr` take a slot, or none for the Pokémon in the editor. `export.text`
returns the sets of the party, a box or all boxes, `export.boxData` the raw slots, `export.boxes` a zip archive. Files are
blobs with a suggested `name`.

## Pokémon editor
A save has at most one Pokémon in the editor. `pokemon.load`, `page`, `set` and `action` return its whole state: slot,
name, `isNew`, `dirty`, `legal`, the number of `problems`, its `sprite`, `types` as `[{"id", "name"}]` and `gender`, the pages
it has, and one page of fields in the form below. `slots.preview` has the same `types`. Suggestions, ribbons and
legality are pages and actions, not methods of their own. `store` puts it in the box as one undo step and returns
`{"save", "pokemon"}`. A failed `set` or `action` changes nothing.

`save.export` with `includeEditor` also puts the edited Pokémon in its slot, in the file only. The recovery copy uses it.

## Forms
```json
{
  "id": "trainer", "title": "Trainer Info",
  "sections": [{
    "title": "General",
    "fields": [
      {"id": "money", "label": "Money", "kind": "int", "value": 3000, "min": 0, "max": 9999999},
      {"id": "badge1", "label": "Trio Badge", "kind": "bool", "value": true},
      {"id": "country", "label": "Country", "kind": "choice", "value": 49, "list": "countries"}
    ],
    "actions": [{"id": "maxMoney", "label": "Max money"}]
  }]
}
```
In use since phase 2: `info`, `int`, `text`, `hex`, `bool`, `choice` and `date`. A section can have a `table` with columns
and labelled rows of fields, and read-only `text` lines. A field can carry `display`, `mark`, `disabled` and special
`characters`; an action can carry `confirm`, the question to ask first. Since phase 5 also `time`
(hours, minutes, seconds) and `page`, a link to the page in `value`. Links and table rows can have a `picture` such as
`item/4`. Since phase 7 also `picture`: `value` is a PNG file as Base64, and unless the field is disabled, tapping the picture
sets the field to the number of the pixel, counted line by line. Options that several fields share are in the page's `lists`, by the name in the field's `list`.
Since the redesign (work item 004) an `info` with a `max` is drawn as a bar, a table row can have a `trend`, `up` or `down`,
and a `choice` a `picture`.

## Save editors
`save.editors` returns `{"editors": [{"id", "title", "group", "about", "icon"}], "later": [titles]}`: what the app has for this save, and what only
PKHeX has. A save has at most one open editor. `form.open`, `page`, `set`, `action` and `import` return its state:
`{"editor", "title", "dirty", "pages", "page", "message"}`. Every call names the `page` to return, and `search` and `limit`
for its list; `page.found` says how many entries match. A page that a link leads to has a `title` and a `parent`.

An action with `file` set works with a file: `import` and `picture` go to `form.import` with a name, or a width, a height and
one brightness byte per pixel. `colorPicture` is the same with four bytes per pixel: blue, green, red and opacity. `export` and `play` go to `form.export`, which returns a blob with a `name`; `play` is a WAV.
`commit` fails with `save_changed` if the save has changed since the editor was opened.

A form edits a clone of the save. `commit` copies it back as one undo step; `cancel` drops it.
