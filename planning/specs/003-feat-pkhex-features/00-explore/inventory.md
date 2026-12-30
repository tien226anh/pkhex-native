# PKHeX feature inventory

Every screen of PKHeX 26.12.02, with the phase in `03-tasks/tasks.md` that covers it. `T0xx` marks the task.

## Main window and tools
| Feature | PKHeX source | Phase |
|---|---|---|
| Open saves, memory cards, multi-save files; choose save type when unclear | `Main.cs`, `SaveHandlerTroubleshooter`, `SAV4BR` slots | 1 (T011) |
| Export save, backups, checksum check, find saves in folders | `Main.cs`, `SAVEditor.cs`, `SAV_FolderList` | 1 |
| Undo and redo | `SlotChangelog` | 1 (T010) |
| Legality check, details and suggestions | `Main.cs` | 2 |
| Showdown import and export (set, party, box, team links) | `Main.cs`, `ShowdownTeam`, `PokepasteTeam` | 4 |
| QR codes | `QR.cs`, `QRDecode` | 4 |
| Load and dump boxes, box exporter | `BoxExporter` | 4 |
| Battle video teams, GO Park entities | `Main.cs` | 4 |
| Box data report, stat chart | `ReportGrid`, `KChart` | 10 |
| PKM, encounter and Mystery Gift databases; search | `SAV_Database`, `SAV_Encounters`, `SAV_MysteryGiftDB`, `EntitySearchSetup` | 10 |
| Batch editor | `BatchEditor` | 10 |
| Settings, languages, shortcuts, about | `SettingsEditor`, `Main.cs` | 11 |

## Pokémon editor (phase 2)
Main, Met, Stats, Moves, Cosmetic and OT/Misc tabs for every format from PK1 to PA9, plus: special text, ribbons, memories and affection, technical records, move shop, plus records, Super Training, contest stats, shiny leaves, catch rate, size and CP, form arguments, status.

## Boxes and slots (phase 3)
Boxes, party, daycare, other slots, box viewer and box list, box layout and names, wallpapers, drag and drop, sort, clear and modify, hover preview, Stadium team viewer (`SAV_GroupViewer`), locked and team slots.

## Editors shared by several generations (phase 5)
| Feature | PKHeX source |
|---|---|
| Items | `SAV_Inventory` |
| Simple trainer info (Gen 1-5) | `SAV_SimpleTrainer` |
| Simple Pokédex (Gen 1-3) | `SAV_SimplePokedex` |
| Event flags and constants | `SAV_EventFlags`, `SAV_EventFlags2` |
| Mystery Gifts in the save | `SAV_Wondercard` |
| Mailbox | `SAV_MailBox` |
| Gift ribbons | `SAV_GiftRibbons` |
| Chatter | `SAV_Chatter` |
| Block data | `SAV_Accessor`, `SAV_BlockDump8` |

## Editors for one generation
| Gen | Editors | Phase |
|---|---|---|
| 1 | Event reset, Hall of Fame | 6 |
| 2 | Misc (Crystal), clock reset | 6 |
| 3 | Misc, Hall of Fame, roamer, clock, Secret Base, Pokéblock case, Box RS wallpaper export | 6 |
| 4 | Pokédex, Misc, Underground, honey trees, Apricorns, Pokéathlon, Safari Zone, Geonet, DLC, Poffin case, Pokégear, Korean conversion; Battle Revolution trainer, gear and battle passes | 7 |
| 5 | Pokédex, Misc, DLC, Medals, Join Avenue, Global Link, Unity Tower, C-Gear skin | 7 |
| 6 | Trainer, Pokédex XY and ORAS, Poké Puffs, Pokéblocks, O-Powers, Super Training, Secret Base, berry field, roamer, Link, Hall of Fame, box layout, Friend Safari, photo and passer-by export | 8 |
| 7 | Trainer (SM/USUM and Let's Go), Pokédex (both), Poké Beans, Zygarde cells, Festival Plaza, Hall of Fame, capture records, event work | 8 |
| 8 | Trainer (three games), Pokédex (three games, with research tasks), raids; BDSP flags, misc, Poffins, Seal stickers, Underground | 9 |
| 9 | Trainer (two games), Pokédex (three screens), raids and seven-star raids, fashion, donuts, Z-A flags | 9 |

## Left out
| Feature | Why |
|---|---|
| Plugins (`PluginLoader`) | They are .NET files loaded while the app runs, which NativeAOT cannot do on any platform |
| QR reading through api.qrserver.com (`QRDecode.cs:16`) | Sends the user's data to a third party over plain HTTP. Codes are read on the device instead |
| Update check, splash screen, cry sounds | Tied to the PKHeX Windows app or to files the user must supply. Can be added on request |
