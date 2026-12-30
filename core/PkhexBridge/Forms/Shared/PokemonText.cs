using PKHeX.Core;

namespace PkhexBridge;

/// <summary>Describes Pokémon that can only be looked at, such as those of a battle video.</summary>
internal static class PokemonText
{
    public static string Describe(PKM pk)
    {
        var strings = GameInfo.Strings;
        var item = pk.HeldItem > 0 && pk.HeldItem < strings.itemlist.Length ? $" @ {strings.itemlist[pk.HeldItem]}" : "";
        var moves = string.Join(", ", new[] { pk.Move1, pk.Move2, pk.Move3, pk.Move4 }.Where(move => move > 0 && move < strings.movelist.Length).Select(move => strings.movelist[move]));
        var species = pk.Species < strings.specieslist.Length ? strings.specieslist[pk.Species] : $"#{pk.Species}";
        return $"{species}, level {pk.Stat_Level}{item}{(moves.Length > 0 ? $": {moves}" : "")}";
    }
}
