using PKHeX.Core;

namespace PkhexBridge;

/// <summary>The Pokémon that moves around the region in generation 3, from SAV_Roamer3.cs.</summary>
internal sealed class Roamer3Form(SAV3 save) : SaveForm
{
    private readonly Roamer3 _roamer = new(save.LargeBlock);

    public override void Add(FormBuilder form, string page)
    {
        if (page != Main)
            throw NoPage();
        form.Section("",
            form.Bool("active", "Roaming", _roamer.IsActive, on => _roamer.IsActive = on),
            form.Choice("species", "Species", _roamer.Species, "species", species => _roamer.Species = (ushort)species),
            form.Hex("pid", "PID", _roamer.PID, 8, pid => _roamer.PID = (uint)pid, Roamer3.IsShiny(_roamer.PID, save) ? "Shiny" : null),
            form.Int("level", "Level", _roamer.CurrentLevel, 0, Experience.MaxLevel, level => _roamer.CurrentLevel = (byte)level),
            form.Int("hp", "Current HP", _roamer.HP_Current, 0, ushort.MaxValue, hp => _roamer.HP_Current = (ushort)hp));
        form.Section("IVs",
            Iv("ivHp", "HP", _roamer.IV_HP, iv => _roamer.IV_HP = iv),
            Iv("ivAtk", "Attack", _roamer.IV_ATK, iv => _roamer.IV_ATK = iv),
            Iv("ivDef", "Defense", _roamer.IV_DEF, iv => _roamer.IV_DEF = iv),
            Iv("ivSpA", "Sp. Atk", _roamer.IV_SPA, iv => _roamer.IV_SPA = iv),
            Iv("ivSpD", "Sp. Def", _roamer.IV_SPD, iv => _roamer.IV_SPD = iv),
            Iv("ivSpe", "Speed", _roamer.IV_SPE, iv => _roamer.IV_SPE = iv));

        FormField Iv(string id, string label, int value, Action<int> set) => form.Int(id, label, value, 0, 31, iv => set((int)iv));
    }
}
