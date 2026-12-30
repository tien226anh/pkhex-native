using PKHeX.Core;

namespace PkhexBridge;

/// <summary>The save types a user can choose when PKHeX does not recognise a file.</summary>
internal static class SaveTypes
{
    public sealed record Entry(string Label, SaveTypeInfo Info)
    {
        public string Id => $"type:{Info.Type}/{Info.SubVersion}/{Info.Language}";
    }

    public static readonly Entry[] All =
    [
        new("Red / Blue", new(SaveFileType.RBY, GameVersion.RB, LanguageID.English)),
        new("Red / Green / Blue (Japanese)", new(SaveFileType.RBY, GameVersion.RB, LanguageID.Japanese)),
        new("Yellow", new(SaveFileType.RBY, GameVersion.YW, LanguageID.English)),
        new("Yellow (Japanese)", new(SaveFileType.RBY, GameVersion.YW, LanguageID.Japanese)),
        new("Gold / Silver", new(SaveFileType.GSC, GameVersion.GS, LanguageID.English)),
        new("Gold / Silver (Japanese)", new(SaveFileType.GSC, GameVersion.GS, LanguageID.Japanese)),
        new("Gold / Silver (Korean)", new(SaveFileType.GSC, GameVersion.GS, LanguageID.Korean)),
        new("Crystal", new(SaveFileType.GSC, GameVersion.C, LanguageID.English)),
        new("Crystal (Japanese)", new(SaveFileType.GSC, GameVersion.C, LanguageID.Japanese)),
        new("Ruby / Sapphire", SaveFileType.RS),
        new("Emerald", SaveFileType.Emerald),
        new("FireRed / LeafGreen", SaveFileType.FRLG),
        new("Diamond / Pearl", SaveFileType.DP),
        new("Platinum", SaveFileType.Pt),
        new("HeartGold / SoulSilver", SaveFileType.HGSS),
        new("Black / White", SaveFileType.BW),
        new("Black 2 / White 2", SaveFileType.B2W2),
        new("X / Y", SaveFileType.XY),
        new("Omega Ruby / Alpha Sapphire", SaveFileType.AO),
        new("Omega Ruby / Alpha Sapphire demo", SaveFileType.AODemo),
        new("Sun / Moon", SaveFileType.SM),
        new("Ultra Sun / Ultra Moon", SaveFileType.USUM),
        new("Let's Go, Pikachu! / Eevee!", SaveFileType.LGPE),
        new("Sword / Shield", SaveFileType.SWSH),
        new("Brilliant Diamond / Shining Pearl", SaveFileType.BDSP),
        new("Legends: Arceus", SaveFileType.LA),
        new("Scarlet / Violet", SaveFileType.SV),
        new("Legends: Z-A", SaveFileType.ZA),
        new("Colosseum", SaveFileType.Colosseum),
        new("XD: Gale of Darkness", SaveFileType.XD),
        new("Pokémon Box Ruby & Sapphire", SaveFileType.RSBox),
        new("Battle Revolution", SaveFileType.BattleRevolution),
        new("My Pokémon Ranch", SaveFileType.Ranch),
        new("Stadium (Japanese, 1998)", SaveFileType.Stadium1J),
        new("Stadium", SaveFileType.Stadium1),
        new("Stadium 2", SaveFileType.Stadium2),
        new("PokéStock (generation 3)", SaveFileType.Bulk3),
        new("PokéStock (generation 4)", SaveFileType.Bulk4),
        new("Pokémon Bank", SaveFileType.Bulk7),
    ];

    public static Entry Get(SaveFileType type) => All.First(entry => entry.Info.Type == type);
}
