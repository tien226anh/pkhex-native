using PKHeX.Core;

namespace PkhexBridge;

// The Battle Frontier of Emerald.
internal sealed partial class Misc3Form
{
    /// <summary>By <see cref="BattleFrontierFacility3"/>, with the name of the symbol.</summary>
    private static readonly (string Name, string Symbol)[] FacilityTitles =
    [
        ("Battle Tower", "Ability"), ("Battle Dome", "Tactics"), ("Battle Palace", "Spirits"), ("Battle Arena", "Guts"),
        ("Battle Factory", "Knowledge"), ("Battle Pike", "Luck"), ("Battle Pyramid", "Brave"),
    ];

    private static readonly IReadOnlyList<ComboItem> Symbols = FormBuilder.Items("None", "Silver", "Gold");

    private int GetSymbol(BattleFrontierFacility3 facility) =>
        !_save.GetEventFlag(BattleFrontier3.GetSymbolSilverFlagIndex(facility)) ? 0 : _save.GetEventFlag(BattleFrontier3.GetSymbolGoldFlagIndex(facility)) ? 2 : 1;

    private void AddFrontier(FormBuilder form)
    {
        form.Section("", form.Bool("pass", "Frontier Pass", _save.GetEventFlag(BattleFrontier3.FrontierPassFlagIndex), on => _save.SetEventFlag(BattleFrontier3.FrontierPassFlagIndex, on)));
        form.Section("Facilities", [.. FacilityTitles.Select((facility, index) =>
        {
            var symbol = GetSymbol((BattleFrontierFacility3)index);
            return FormBuilder.Link($"facility:{index}", facility.Name, symbol == 0 ? "No symbol" : $"{Symbols[symbol].Text} {facility.Symbol} Symbol");
        })]);
    }

    private static string GetTitle(BattleFrontierStatType3 stat) => stat switch
    {
        BattleFrontierStatType3.CurrentStreak => "Current streak",
        BattleFrontierStatType3.RecordStreak => "Record streak",
        BattleFrontierStatType3.CurrentSwapped => "Pokémon swapped, current",
        BattleFrontierStatType3.RecordSwapped => "Pokémon swapped, record",
        BattleFrontierStatType3.RecordCleared => "Times cleared",
        _ => "Championships",
    };

    private void AddFacility(FormBuilder form, SAV3E save, BattleFrontierFacility3 facility)
    {
        (form.Title, form.Parent) = (FacilityTitles[(int)facility].Name, "frontier");
        form.Section("", form.Choice("symbol", $"{FacilityTitles[(int)facility].Symbol} Symbol", GetSymbol(facility), Symbols, symbol =>
        {
            _save.SetEventFlag(BattleFrontier3.GetSymbolSilverFlagIndex(facility), symbol >= 1);
            _save.SetEventFlag(BattleFrontier3.GetSymbolGoldFlagIndex(facility), symbol == 2);
        }));

        var modes = Enum.GetValues<BattleFrontierBattleMode3>()[..BattleFrontier3.GetModeCount(facility)];
        foreach (var mode in modes)
        {
            var title = modes.Length == 1 ? "Results" : mode == BattleFrontierBattleMode3.Linked ? "Link multi" : mode.ToString();
            var table = form.Table(title, "Level 50", "Open level");
            foreach (var stat in BattleFrontier3.GetValidStats(facility))
            {
                table.Rows.Add(new FormRow(GetTitle(stat), Both((record, name) => form.Int($"{stat}{mode}{(int)record}", $"{GetTitle(stat)}, {name}",
                    save.SmallBlock.BattleFrontier.GetStat(facility, mode, record, stat), 0, MaxCount, value =>
                    {
                        var results = save.SmallBlock.BattleFrontier;
                        results.SetStat(facility, mode, record, stat, (ushort)value);
                    }))));
            }
            table.Rows.Add(new FormRow("Challenge goes on", Both((record, name) => form.Bool($"continue{mode}{(int)record}", $"Challenge goes on, {name}",
                save.SmallBlock.BattleFrontier.GetContinueFlag(facility, mode, record), on =>
                {
                    var results = save.SmallBlock.BattleFrontier;
                    results.SetContinueFlag(facility, mode, record, on);
                }))));
        }

        static FormField[] Both(Func<BattleFrontierRecordType3, string, FormField> create) =>
            [create(BattleFrontierRecordType3.Level50, "level 50"), create(BattleFrontierRecordType3.OpenLevel, "open level")];
    }
}
