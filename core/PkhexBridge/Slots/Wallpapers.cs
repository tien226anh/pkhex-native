using PKHeX.Core;
using static PkhexBridge.Wallpaper;

namespace PkhexBridge;

/// <summary>The wallpapers of each game, in its own order. Ported from SAV_BoxLayout.cs in PKHeX.WinForms.</summary>
internal static class Wallpapers
{
    /// <summary>Empty if boxes have no wallpaper.</summary>
    public static IReadOnlyList<string> GetNames(SaveFile save) => save is not IBoxDetailWallpaper ? [] : save switch
    {
        SAV3RS => [.. First(12), .. Named(PolkaDot, PokemonCenter, Machine3, Plain)],
        SAV3E => [.. First(12), .. Named(PolkaDot, PokemonCenter, Machine3, Simple, Friends)],
        SAV3FRLG => [.. First(12), .. Named(Stars, PokemonCenter, Tiles, Simple)],
        SAV3RSBox => [.. First(12), .. Named(PolkaDot, PokemonCenter, Machine3, Plain, Flower, Tiles, Carpet, Ruin, MyWallpaper)],
        SAV4DP => [.. First(16), .. Named(DiamondPearl)],
        SAV4Pt => [.. First(16), .. Named(Platinum)],
        SAV4HGSS => [.. First(16), .. Named(Heart, Soul, BigBrother, Pokeathlon, Trio, SpikyPika, KimonoGirl, Revival)],
        SAV5BW => [.. First(16), .. Named(Reshiram, Zekrom, Monochrome, TeamPlasma, Munna, Zoroark, Subway, Musical)],
        SAV5B2W2 => [.. First(16), .. Named(Monochrome, TeamPlasma, Movie, PWT, Kyurem1, Kyurem2, Reshiram, Zekrom)],
        SAV8BS => [.. First(16), .. Named(DiamondPearl), .. Named(Platinum).Select(name => $"{name} (Platinum)")],
        { Generation: 6 } => First(24),
        { Generation: 7 } => First(16),
        { Generation: 8 } => Numbered(19),
        { Generation: 9 } => Numbered(20),
        _ => [],
    };

    private static readonly Wallpaper[] DiamondPearl = [Space, Backyard, Nostalgic, Torchic, Trio, Pikapika, Legend, TeamGalactic];
    private static readonly Wallpaper[] Platinum = [Distortion, Contest, Nostalgic, Croagunk, Trio, Pikapika, Legend, TeamGalactic];

    private static string[] First(int count) => GameInfo.Strings.wallpapernames[..count];
    private static IEnumerable<string> Named(params Wallpaper[] wallpapers) => wallpapers.Select(wallpaper => GameInfo.Strings.wallpapernames[(int)wallpaper]);
    private static string[] Numbered(int count) => [.. Enumerable.Range(1, count).Select(number => $"Wallpaper {number}")];
}

/// <summary>The order of PKHeX's list of names.</summary>
internal enum Wallpaper : byte
{
    Forest, City, Desert, Savanna, Crag, Volcano, Snow, Cave, Beach, Seafloor, River, Sky, PokemonCenter, Machine, Checks, Simple,
    Special1, Special2, Special3, Special4, Special5, Special6, Special7, Special8,
    PolkaDot, Machine3, Plain, Friends, Stars, Tiles, Flower, Carpet, Ruin, MyWallpaper,
    Space, Backyard, Nostalgic, Torchic, Trio, Pikapika, Legend, TeamGalactic, Distortion, Contest, Croagunk,
    Heart, Soul, BigBrother, Pokeathlon, SpikyPika, KimonoGirl, Revival,
    Reshiram, Zekrom, Monochrome, TeamPlasma, Munna, Zoroark, Subway, Musical, Movie, PWT, Kyurem1, Kyurem2,
}
