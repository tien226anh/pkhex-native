using System.Globalization;
using PKHeX.Core;

namespace PkhexBridge;

/// <summary>What a Daycare holds besides the Pokémon, which PKHeX shows next to them in SAVEditor.cs.</summary>
internal sealed class DaycareForm(SaveFile save) : SaveForm
{
    public static bool HasDetails(SaveFile save) =>
        SlotAccess.GetDaycares(save).Any(daycare => daycare is IDaycareEggState or IDaycareExperience || GetSeedDigits(daycare) > 0);

    public override void Add(FormBuilder form, string page)
    {
        if (page != Main)
            throw NoPage();
        var daycares = SlotAccess.GetDaycares(save);
        for (var i = 0; i < daycares.Count; i++)
        {
            var section = form.Section(daycares.Count == 1 ? "" : $"Daycare {i + 1}");
            AddDaycare(form, section.Fields, daycares[i], $"{i}");
        }
    }

    private void AddDaycare(FormBuilder form, List<FormField> fields, IDaycareStorage daycare, string id)
    {
        for (var i = 0; i < daycare.DaycareSlotCount; i++)
        {
            var slot = i;
            var pk = new SlotInfoMisc(daycare.GetDaycareSlot(slot), slot) { Type = StorageSlotType.Daycare }.Read(save);
            var occupied = daycare.IsDaycareOccupied(slot) && pk.Species != 0;
            fields.Add(FormBuilder.Info($"pokemon{id}{slot}", $"Pokémon {slot + 1}", occupied ? SlotMethods.GetSpeciesName(pk) : "None"));
            if (daycare is IDaycareExperience experience && occupied)
            {
                fields.Add(form.Int($"exp{id}{slot}", $"Exp. gained by Pokémon {slot + 1}", experience.GetDaycareEXP(slot), 0, uint.MaxValue,
                    value => experience.SetDaycareEXP(slot, (uint)value)));
            }
        }
        if (daycare is IDaycareEggState egg)
            fields.Add(form.Bool($"egg{id}", "Egg available", egg.IsEggAvailable, on => egg.IsEggAvailable = on));
        if (GetSeedDigits(daycare) is > 0 and var digits)
            fields.Add(form.Bytes($"seed{id}", "Seed", GetSeed(daycare), digits, text => SetSeed(daycare, text), "What the next egg will be like"));
    }

    private static int GetSeedDigits(IDaycareStorage daycare) => daycare switch
    {
        SAV5BW => 0, // this game does not store it
        IDaycareRandomState<ushort> => 4,
        IDaycareRandomState<uint> => 8,
        IDaycareRandomState<ulong> => 16,
        IDaycareRandomState<UInt128> => 32,
        _ => 0,
    };

    private static string GetSeed(IDaycareStorage daycare) => daycare switch
    {
        IDaycareRandomState<ushort> state => $"{state.Seed:X4}",
        IDaycareRandomState<uint> state => $"{state.Seed:X8}",
        IDaycareRandomState<ulong> state => $"{state.Seed:X16}",
        IDaycareRandomState<UInt128> state => $"{state.Seed:X32}",
        _ => "",
    };

    private static void SetSeed(IDaycareStorage daycare, string text)
    {
        var seed = UInt128.Parse(text, NumberStyles.HexNumber);
        switch (daycare)
        {
            case IDaycareRandomState<ushort> state: state.Seed = (ushort)seed; break;
            case IDaycareRandomState<uint> state: state.Seed = (uint)seed; break;
            case IDaycareRandomState<ulong> state: state.Seed = (ulong)seed; break;
            case IDaycareRandomState<UInt128> state: state.Seed = seed; break;
        }
    }
}
