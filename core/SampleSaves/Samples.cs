using PKHeX.Core;

namespace SampleSaves;

/// <summary>Builds saves from scratch, so tests and demos never need a real one.</summary>
public static class Samples
{
    /// <summary>Slot 0: a legal encounter. Slot 1: a shiny, nicknamed, illegal Pikachu.</summary>
    public static byte[] Create(GameVersion version)
    {
        var sav = BlankSaveFile.Get(version, "Ash");
        ParseSettings.InitFromSaveFileData(sav); // legality depends on this global state
        sav.SetBoxSlotAtIndex(LegalPokemon(sav), 0, 0);
        sav.SetBoxSlotAtIndex(IllegalPikachu(sav), 0, 1);
        return sav.Write().ToArray();
    }

    private static PKM LegalPokemon(SaveFile sav)
    {
        for (ushort species = 1; species <= sav.MaxSpeciesID; species++)
        {
            var template = sav.BlankPKM;
            template.Species = species;
            foreach (var encounter in EncounterMovesetGenerator.GenerateEncounters(template, sav, ReadOnlyMemory<ushort>.Empty, sav.Version))
            {
                if (encounter.IsEgg)
                    continue;
                var pk = encounter.ConvertToPKM(sav);
                if (pk.GetType() == template.GetType() && new LegalityAnalysis(pk, StorageSlotType.Box).Valid)
                    return pk;
            }
        }
        throw new InvalidOperationException($"No legal encounter found for {sav.Version}.");
    }

    private static PKM IllegalPikachu(SaveFile sav)
    {
        var pk = sav.BlankPKM;
        pk.Species = (ushort)Species.Pikachu;
        pk.SetNickname("Sparky");
        pk.CurrentLevel = 50;
        pk.SetShiny();
        pk.RefreshChecksum();
        return pk;
    }
}
