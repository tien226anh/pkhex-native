using PKHeX.Core;

namespace SampleSaves;

/// <summary>Builds saves from scratch, so tests and demos never need a real one.</summary>
public static class Samples
{
    public static byte[] Create(GameVersion version)
    {
        var sav = BlankSaveFile.Get(version, "Ash");
        Fill(sav);
        if (sav is SAV5 bw)
            Blanks.ClearEncrypted(bw);
        return sav.Write().ToArray();
    }

    /// <summary>Slot 0: a legal encounter. Slot 1: a shiny, nicknamed, illegal Pikachu.</summary>
    public static void Fill(SaveFile sav)
    {
        ParseSettings.InitFromSaveFileData(sav); // legality depends on this global state
        sav.SetBoxSlotAtIndex(LegalPokemon(sav), 0, 0);
        sav.SetBoxSlotAtIndex(IllegalPikachu(sav), 0, 1);
    }

    private static PKM LegalPokemon(SaveFile sav)
    {
        for (ushort species = 1; species <= sav.MaxSpeciesID; species++)
        {
            var template = sav.BlankPKM;
            template.Species = species;
            foreach (var encounter in EncounterMovesetGenerator.GenerateEncounters(template, sav, ReadOnlyMemory<ushort>.Empty, sav.Version))
            {
                if (encounter.IsEgg || encounter is MysteryGift)
                    continue; // gifts are hard to recognise once something about them changes
                var pk = encounter.ConvertToPKM(sav);
                if (pk is PB7 partner)
                    partner.ResetSpiritMood(); // the only value in a box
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
