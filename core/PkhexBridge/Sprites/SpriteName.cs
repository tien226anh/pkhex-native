using PKHeX.Core;

namespace PkhexBridge;

/// <summary>
/// Names of the pictures that `mise run sprites` downloads. Ported from SpriteName.cs, SpriteBuilder.cs and
/// SpriteUtil.cs in PKHeX.Drawing.PokeSprite.
/// </summary>
internal static class SpriteName
{
    /// <summary>The Pokémon and its form, with "s" at the end if it is shiny, for example "25-1s".</summary>
    public static string Get(PKM pk, SaveFile save)
    {
        var form = GetForm(pk, save);
        var name = pk.Species.ToString();
        if (form != 0)
            name += $"-{form}{GetSuffix(pk.Species, form, pk.Context)}";
        if (pk.Gender == 1 && GenderedSprite.Contains(pk.Species))
            name += "f";
        if (pk.Species == (int)Species.Alcremie)
            name += (form == 0 ? "-0" : "") + $"-{((pk as IFormArgument)?.FormArgument ?? 0)}";
        return pk.IsShiny ? name + "s" : name;
    }

    /// <summary>The picture of a Pokémon that is not one of its own, for a form.</summary>
    public static string Get(ushort species, byte form = 0, bool isShiny = false) =>
        $"pokemon/{species}{(form == 0 ? "" : $"-{form}")}{(isShiny ? "s" : "")}";

    /// <summary>The held item, "egg" for an egg without one, or null.</summary>
    public static string? GetItem(PKM pk)
    {
        var item = pk.SpriteItem;
        if (item <= 0)
            return pk.IsEgg ? "egg" : null;
        return HeldItemLumpUtil.GetIsLump(item, pk.Context) switch
        {
            HeldItemLumpImage.TechnicalMachine => "tm",
            HeldItemLumpImage.TechnicalRecord => "tr",
            _ => item.ToString(),
        };
    }

    private static byte GetForm(PKM pk, SaveFile save)
    {
        if (DefaultFormSprite.Contains(pk.Species))
            return 0;
        var form = FormInfo.IsTotemForm(pk.Species, pk.Form, pk.Context) ? FormInfo.GetTotemBaseForm(pk.Species, pk.Form) : pk.Form;
        return (Species)pk.Species switch
        {
            // From Legends: Z-A on, its icon always shows the active form.
            Species.Xerneas when pk.Context == EntityContext.Gen9a => 1,
            Species.Deoxys when pk.Context == EntityContext.Gen3 => save.Version switch
            {
                GameVersion.FR => 1,
                GameVersion.LG => 2,
                GameVersion.E => 3,
                _ => 0,
            },
            // Generation 4 has one more type here, which no other game has.
            Species.Arceus when pk.Context == EntityContext.Gen4 => form > 9 ? (byte)(form - 1) : form == 9 ? (byte)0 : form,
            _ => form,
        };
    }

    private static string GetSuffix(ushort species, byte form, EntityContext context) => (Species)species switch
    {
        Species.Pikachu when context == EntityContext.Gen6 => "c",
        Species.Pikachu when form == 8 => "p",
        Species.Eevee when form == 1 => "p",
        _ => "",
    };

    private static ReadOnlySpan<ushort> DefaultFormSprite =>
    [
        (ushort)Species.Mothim, (ushort)Species.Scatterbug, (ushort)Species.Spewpa, (ushort)Species.Rockruff, (ushort)Species.Mimikyu,
        (ushort)Species.Sinistea, (ushort)Species.Polteageist, (ushort)Species.Urshifu, (ushort)Species.Dudunsparce,
        (ushort)Species.Poltchageist, (ushort)Species.Sinistcha,
    ];

    private static ReadOnlySpan<ushort> GenderedSprite =>
    [
        (ushort)Species.Hippopotas, (ushort)Species.Hippowdon, (ushort)Species.Unfezant,
        (ushort)Species.Frillish, (ushort)Species.Jellicent, (ushort)Species.Pyroar,
    ];
}
