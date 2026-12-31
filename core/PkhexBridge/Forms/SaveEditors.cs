using PKHeX.Core;

namespace PkhexBridge;

/// <param name="Id">Stays the same between versions of the app.</param>
/// <param name="Group">What the editor belongs to, for the user. One of <see cref="SaveEditors.Groups"/>.</param>
/// <param name="About">What can be changed with it, in a few words.</param>
/// <param name="Icon">The name of an icon that the app has.</param>
/// <param name="IsOffered">Whether PKHeX has this editor for a save.</param>
/// <param name="Create">Opens the editor for a copy of a save, which came from the file in the second argument. Null if this app does not have it yet.</param>
/// <param name="Supports">Set if <paramref name="Create"/> does not work for every save that PKHeX has the editor for.</param>
/// <param name="IsElsewhere">Another screen of the app does what this editor does.</param>
internal sealed record SaveEditor(
    string Id, string Title, string Group, string About, string Icon, Func<SaveFile, bool> IsOffered, Func<SaveFile, OpenedSave, SaveForm>? Create = null, Func<SaveFile, bool>? Supports = null,
    bool IsElsewhere = false)
{
    public bool IsReady(SaveFile save) => Create is not null && (Supports is null || Supports(save));
}

/// <summary>All save editors of PKHeX and which saves have them, from ToggleViewMisc in PKHeX's SAVEditor.cs.</summary>
internal static class SaveEditors
{
    private const string Trainer = "Trainer";
    private const string Places = "Places";
    private const string Online = "Gifts and online";
    private const string Advanced = "Advanced";

    /// <summary>In the order in which the app shows them.</summary>
    public static readonly string[] Groups = [Trainer, Places, Online, Advanced];

    public static IReadOnlyList<SaveEditor> GetOffered(SaveFile save) =>
        !save.State.Exportable || save is BulkStorage ? [] : [.. All.Where(editor => editor.IsOffered(save)).OrderBy(editor => Array.IndexOf(Groups, editor.Group))];

    public static readonly SaveEditor[] All =
    [
        // For every generation. Those with a gap in Supports have an editor of their own for the remaining games.
        new("trainer", "Trainer Info", Trainer, "Name, money, badges and play time", "person", save => save.HasParty || save is SAV7b, (save, _) => save is SAV4BR wii ? new RevolutionTrainerForm(wii) : new TrainerForm(save), save => save.Generation < 6),
        new("items", "Items", Trainer, "Every pocket of the bag", "bag", save => (save.HasParty && save is not SAV4BR) || save is SAV7b, (save, _) => new ItemsForm(save)),
        new("pokedex", "Pokédex", Trainer, "Which Pokémon were seen and caught", "book", save => save.HasPokeDex,
            (save, _) => save switch
            {
                SAV4 sav4 => new Pokedex4Form(sav4),
                SAV5 sav5 => new Pokedex5Form(sav5),
                _ => new PokedexForm(save),
            }, save => save is SAV1 or SAV2 or SAV3 or SAV4 or SAV5),
        new("flags", "Event Flags", Advanced, "What has happened in the story", "flag", save => save is IEventFlag37 or IEventFlagProvider37 or SAV1 or SAV2 or SAV8BS or SAV7b or SAV9ZA,
            EventFlagsForm.Create, save => save is IEventFlag37 or IEventFlagProvider37 or SAV1 or SAV2),
        new("gifts", "Mystery Gifts", Online, "Received gifts and cards to collect", "gift", save => save is IMysteryGiftStorageProvider, (save, _) => new GiftsForm(save)),
        new("giftRibbons", "Gift Ribbons", Online, "Ribbons that events give to Pokémon", "ribbon", save => save is IGiftRibbons, (save, _) => new GiftRibbonsForm(save)),
        new("mail", "Mailbox", Online, "Letters and who wrote them", "mail", save => save is SAV2 or SAV2Stadium or SAV3 or SAV4 or SAV5, (save, _) => new MailForm(save)),
        new("daycare", "Daycare", Places, "Eggs, steps and experience", "egg", DaycareForm.HasDetails, (save, _) => new DaycareForm(save)),
        new("chatter", "Chatter", Trainer, "The recording Chatot plays", "sound", save => save is SAV4 or SAV5, (save, _) => new ChatterForm(save)),
        new("blocks", "Block Data", Advanced, "The raw data of the save", "code", _ => true, BlocksForm.Create),
        new("boxLayout", "Box Layout", Trainer, "Names and wallpapers of boxes", "boxes", save => save is IBoxDetailName, IsElsewhere: true),
        new("otherSlots", "Other Slots", Trainer, "Pokémon outside the boxes", "boxes", save => save is SAV_STADIUM, IsElsewhere: true),
        new("hallOfFame", "Hall of Fame", Trainer, "The teams that beat the Pokémon League", "trophy", save => save is ISaveBlock6Main or SAV7 or SAV3 { IsMisconfiguredSize: false } or SAV1,
            (save, _) => save is SAV1 rby ? new HallOfFame1Form(rby) : new HallOfFame3Form((SAV3)save), save => save is SAV1 or SAV3),
        new("misc", "Misc Edits", Trainer, "Records, minigames and everything else", "more", save => save is SAV2 { Version: GameVersion.C } or SAV3 or SAV4 or SAV5 or SAV8BS,
            (save, _) => save switch
            {
                SAV2 crystal => new CrystalForm(crystal),
                SAV3 gba => new Misc3Form(gba),
                SAV4 ds => new Misc4Form(ds),
                _ => new Misc5Form((SAV5)save),
            }, save => save is not SAV8BS),

        // Generations 2 and 3
        new("clock", "Clock (RTC)", Advanced, "The clock inside the game", "clock", save => (save.Generation == 2 && save is not SAV2Stadium) || save is SAV3 { SmallBlock: ISaveBlock3SmallHoenn },
            (save, _) => save is SAV2 gsc ? new Clock2Form(gsc) : new Clock3Form((ISaveBlock3SmallHoenn)((SAV3)save).SmallBlock)),
        new("roamer", "Roamer", Places, "The Pokémon that travels the region", "paw", save => save is SAV3 or SAV6XY, (save, _) => new Roamer3Form((SAV3)save), save => save is SAV3),
        new("secretBase", "Secret Base", Places, "Your base and those of others", "home", save => save is SAV6AO or SAV3 { LargeBlock: ISaveBlock3LargeHoenn },
            (save, _) => new SecretBase3Form((ISaveBlock3LargeHoenn)((SAV3)save).LargeBlock), save => save is SAV3),
        new("wallpaper", "Save My Wallpaper", Trainer, "The picture behind your boxes", "picture", save => save is SAV3RSBox, (save, _) => new WallpaperForm((SAV3RSBox)save)),

        // Generation 4
        new("korean", "Korean Save Conversion", Advanced, "Change between Korean and other languages", "language", save => save is SAV4, (save, _) => new KoreanForm((SAV4)save)),
        new("honeyTree", "Honey Tree", Places, "Which Pokémon come to the honey", "tree", save => save is SAV4Sinnoh, (save, _) => new HoneyTreeForm((SAV4Sinnoh)save)),
        new("underground", "Underground", Places, "Spheres, traps, goods and score", "gem", save => save is SAV4Sinnoh or SAV8BS, (save, _) => new UndergroundForm((SAV4Sinnoh)save), save => save is SAV4Sinnoh),
        new("geonet", "Geonet", Places, "Where in the world you met players", "globe", save => save is SAV4, (save, _) => new GeonetForm((SAV4)save)),
        new("apricorns", "Apricorns", Trainer, "How many of each colour you have", "berry", save => save is SAV4HGSS, (save, _) => new ApricornForm((SAV4HGSS)save)),
        new("pokeathlon", "Pokéathlon", Places, "Points, medals, records and data cards", "trophy", save => save is SAV4HGSS, (save, _) => new PokeathlonForm((SAV4HGSS)save)),
        new("safariZone", "Safari Zone", Places, "Areas and the objects in them", "map", save => save is SAV4HGSS, (save, _) => new SafariForm((SAV4HGSS)save)),
        new("battlePasses", "Battle Passes", Trainer, "Your passes and their teams", "card", save => save is SAV4BR, (save, _) => new BattlePassForm((SAV4BR)save)),
        new("gear", "Gear", Trainer, "Clothes for the trainer on a pass", "shirt", save => save is SAV4BR, (save, _) => new RevolutionGearForm((SAV4BR)save)),
        new("downloads", "Downloaded Content", Online, "Skins, battle videos and other downloads", "download", save => save is SAV5 or SAV4HGSS or SAV4Pt,
            (save, _) => save is SAV5 ds ? new Downloads5Form(ds) : new BattleVideo4Form((SAV4)save)),

        // Generation 5
        new("globalLink", "Pokémon Global Link", Online, "Dream World items and furniture", "cloud", save => save is SAV5, (save, _) => new GlobalLinkForm((SAV5)save)),
        new("unityTower", "Unity Tower", Places, "Places on the globe and floors", "globe", save => save is SAV5, (save, _) => new GeonetForm((SAV5)save)),
        new("joinAvenue", "Join Avenue", Places, "Shops, visitors and fans", "home", save => save is SAV5B2W2, (save, _) => new JoinAvenueForm((SAV5B2W2)save)),
        new("medals", "Medals", Trainer, "Medals you earned and when", "trophy", save => save is SAV5B2W2, (save, _) => new Medals5Form((SAV5B2W2)save)),

        // Generation 6
        new("pokeblocks", "Pokéblocks", Trainer, "How many of each colour you have", "berry", save => save is SAV6AO),
        new("pokePuffs", "Poké Puffs", Trainer, "The puffs you own", "berry", save => save is ISaveBlock6Main),
        new("photo", "Save PGL .JPEG", Online, "The picture for the Global Link", "picture", save => save is ISaveBlock6Main),
        new("linkData", "Link Data", Online, "Pokémon and items from Pokémon Link", "cloud", save => save is ISaveBlock6Main),
        new("superTraining", "Super Training", Places, "Training bags and best times", "trophy", save => save is ISaveBlock6Main),
        new("passersby", "Passersby", Online, "Players you passed or met online", "person", save => save is ISaveBlock6Main),
        new("oPowers", "O-Powers", Trainer, "Powers and their levels", "bolt", save => save is ISaveBlock6Main),
        new("berryField", "Berry Field", Places, "What grows in your field", "tree", save => save is SAV6XY),
        new("friendSafari", "Friend Safari", Places, "The safaris of your friends", "map", save => save is SAV6XY),

        // Generation 7
        new("pokeBeans", "Poké Beans", Trainer, "How many beans you have", "berry", save => save is SAV7),
        new("cells", "Cells/Stickers", Places, "Zygarde Cells or Totem Stickers", "gem", save => save is SAV7),
        new("festivalPlaza", "Festival Plaza", Places, "Facilities, rank and coins", "home", save => save is SAV7),

        // Generation 8
        new("sealStickers", "Seal Stickers", Trainer, "Stickers for your Ball Capsules", "picture", save => save is SAV8BS),
        new("poffins", "Poffins", Trainer, "The Poffins you own", "berry", save => save is SAV8BS),
        new("raids", "Raids", Places, "Dens or crystals on the map", "bolt", save => save is SAV8SWSH or SAV9SV),
        new("raids1", "Raids (DLC 1)", Places, "Those of the first expansion", "bolt", save => save is SAV8SWSH { SaveRevision: >= 1 } or SAV9SV { SaveRevision: >= 1 }),
        new("raids2", "Raids (DLC 2)", Places, "Those of the second expansion", "bolt", save => save is SAV8SWSH { SaveRevision: >= 2 } or SAV9SV { SaveRevision: >= 2 }),

        // Generation 9
        new("raids7", "Raids (7 Star)", Places, "The strongest event raids", "bolt", save => save is SAV9SV),
        new("fashion", "Fashion", Trainer, "Clothes and accessories", "shirt", save => save is SAV9SV or SAV9ZA),
        new("donuts", "Donuts", Trainer, "The donuts you own", "berry", save => save is SAV9ZA { SaveRevision: >= 1 }),
    ];
}
