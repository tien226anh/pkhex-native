using PKHeX.Core;

namespace PkhexBridge;

internal sealed record BoxArgs(int Save, int Index);

internal sealed record BoxInfo(int Index, string Name, int SlotCount, IReadOnlyList<PokemonInfo> Pokemon);

internal sealed record PokemonInfo(
    int Slot, int SpeciesId, string Species, string Form, string Nickname,
    int Level, bool Shiny, bool Egg, bool Legal, string LegalityReport);

internal static class SlotMethods
{
    public static void Register(MethodTable methods) =>
        methods.Add("slots.box", BridgeJson.Default.BoxArgs, BridgeJson.Default.ResultBoxInfo, (args, _) => Box(args));

    /// <summary>Lists the occupied slots of one box, with a legality check for each.</summary>
    private static BoxInfo Box(BoxArgs args)
    {
        var save = Sessions.Get(args.Save).Save;
        var index = args.Index;
        if ((uint)index >= (uint)save.BoxCount)
            throw new BridgeException("invalid_box", $"Box {index + 1} does not exist in this save.");

        ParseSettings.InitFromSaveFileData(save);
        var pokemon = new List<PokemonInfo>();
        for (var slot = 0; slot < save.BoxSlotCount; slot++)
        {
            var pk = save.GetBoxSlotAtIndex(index, slot);
            if (pk.Species != 0)
                pokemon.Add(Describe(pk, slot));
        }
        var name = BoxUtil.GetBoxNames(save)[index];
        if (string.IsNullOrWhiteSpace(name))
            name = BoxDetailNameExtensions.GetDefaultBoxName(index);
        return new BoxInfo(index, name, save.BoxSlotCount, pokemon);
    }

    private static PokemonInfo Describe(PKM pk, int slot)
    {
        var strings = GameInfo.Strings;
        var legality = new LegalityAnalysis(pk, StorageSlotType.Box);
        var species = pk.Species < strings.Species.Count ? strings.Species[pk.Species] : $"#{pk.Species}";
        return new PokemonInfo(slot, pk.Species, species,
            FormConverter.GetStringFromForm(pk.Species, pk.Form, strings, pk.Context),
            pk.Nickname, pk.CurrentLevel, pk.IsShiny, pk.IsEgg, legality.Valid, legality.Report());
    }
}
