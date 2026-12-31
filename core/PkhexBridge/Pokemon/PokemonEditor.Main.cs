using PKHeX.Core;

namespace PkhexBridge;

internal sealed partial class PokemonEditor
{
    private const int PokerusNone = 0;
    private const int PokerusInfected = 1;
    private const int PokerusCured = 2;

    private bool HasHeldItem => Format >= 2 && Save is not (SAV7b or SAV8LA or Bank7);

    /// <summary>Generation 3 to 5 Pokémon use the PID as encryption constant in later formats.</summary>
    private bool SharesPid => HasPidAsConstant(_pk);
    private static bool HasPidAsConstant(PKM pk) => pk.Format >= 6 && pk.Generation is 3 or 4 or 5;

    private void AddMain(FormBuilder form)
    {
        var general = form.Section().Fields;
        AddForm(form, general);
        general.Add(form.Int("exp", "Experience", _pk.EXP, 0, Experience.GetEXP(Experience.MaxLevel, _pk.PersonalInfo.EXPGrowth), exp => _pk.EXP = (uint)exp));
        if (Format >= 2)
            AddGender(form, general);
        if (Format >= 8)
            general.Add(form.Choice("statNature", "Nature for stats", (int)_pk.StatAlignment, Lists.Natures, nature => _pk.StatAlignment = (Nature)nature));
        if (_pk is PA9)
        {
            general.Add(form.Choice("abilitySlot", "Ability slot", _pk.AbilityNumber,
                [new ComboItem("First", 1), new ComboItem("Second", 2), new ComboItem("Hidden", 4)], slot => _pk.AbilityNumber = slot));
        }
        if (Format >= 2)
        {
            general.Add(form.Int("friendship", _pk.IsEgg ? "Egg cycles left" : "Friendship",
                _pk.OriginalTrainerFriendship, 0, byte.MaxValue, value => _pk.OriginalTrainerFriendship = (byte)value));
        }
        general.Add(_pk is GBPKM
            ? FormBuilder.Info("language", "Language of the name", Lists.Languages.FirstOrDefault(item => item.Value == Language)?.Text ?? $"#{Language}")
            : form.Choice("language", "Language", Language, Lists.Languages, SetLanguage));
        general.Add(form.Bool("nicknamed", "Has a nickname", _pk.IsNicknamed, SetNicknamed,
            disabled: Format < 4 && !_pk.IsNicknamed)); // these games only compare the name
        if (Format >= 2)
            general.Add(form.Bool("egg", "Egg", _pk.IsEgg, SetEgg));
        if (_pk is PK5 pk5)
            general.Add(form.Bool("nSparkle", "N's sparkle", pk5.NSparkle, value => pk5.NSparkle = value));
        if (_pk is PK1 pk1)
            AddCatchRate(form, pk1);
        if (Format >= 2)
            AddPokerus(form);
        if (_pk is IShadowCapture shadow)
            AddShadow(form, shadow);
        if (_pk is IRegionOrigin origin && Save is not SAV7b)
        {
            form.Section("Console",
                form.Choice("country", "Country", origin.Country, "countries", country => (origin.Country, origin.Region) = ((byte)country, 0)),
                form.Choice("region", "Region", origin.Region, Lists.Regions(origin.Country), region => origin.Region = (byte)region),
                form.Choice("consoleRegion", "3DS region", origin.ConsoleRegion, Lists.ConsoleRegions, region => origin.ConsoleRegion = (byte)region));
        }
        AddPersonality(form);
    }

    private void AddPersonality(FormBuilder form)
    {
        var section = form.Section(Format >= 3 ? "Personality" : "Shiny");
        if (Format >= 3)
        {
            var details = $"Shiny value {_pk.PSV:0000}" + (_pk.IsShiny ? $", XOR {_pk.ShinyXor}" : "");
            section.Fields.Add(form.Hex("pid", "PID", _pk.PID, 8, SetPid, details));
            section.Actions.Add(form.Action("rerollPid", "New PID", () => ChangePid(() => _pk.SetPIDGender(_pk.Gender))));
        }
        if (SharesPid)
        {
            section.Fields.Add(FormBuilder.Info("ec", "Encryption constant (from the PID)", $"{_pk.EncryptionConstant:X8}"));
        }
        else if (Format >= 6)
        {
            section.Fields.Add(form.Hex("ec", "Encryption constant", _pk.EncryptionConstant, 8, ec => _pk.EncryptionConstant = (uint)ec));
            section.Actions.Add(form.Action("rerollEc", "New encryption constant", () => _pk.SetRandomEC()));
        }
        if (_pk.IsShiny)
        {
            section.Actions.Add(form.Action("notShiny", "Make it not shiny", MakeNotShiny));
        }
        else
        {
            section.Actions.Add(form.Action("shiny", "Make it shiny", () => ChangePid(() => _pk.SetShiny(Shiny.Random))));
            if (Format >= 8)
            {
                section.Actions.Add(form.Action("shinyStar", "Shiny with stars", () => ChangePid(() => _pk.SetShiny(Shiny.AlwaysStar))));
                section.Actions.Add(form.Action("shinySquare", "Shiny with squares", () => ChangePid(() => _pk.SetShiny(Shiny.AlwaysSquare))));
            }
        }
    }

    private void MakeNotShiny()
    {
        if (Format >= 3)
        {
            ChangePid(() => _pk.SetPIDGender(_pk.Gender));
            return;
        }
        // Shininess, gender and Unown's form all come from the IVs. A defense other than 10 is never shiny and changes the least.
        _pk.IV_DEF = 11;
    }

    /// <summary>
    /// PKHeX tries random PIDs until one fits. That never ends if the current gender or nature cannot exist, and it
    /// ignores the nature if the original game is not one of generation 3 or 4.
    /// </summary>
    private void ChangePid(Action change)
    {
        var version = _pk.Version;
        _pk.Gender = _pk.GetSaneGender();
        if (Format >= 5 && !_pk.Nature.IsFixed)
            _pk.Nature = Nature.Serious;
        if (Format is 3 or 4 && version.Generation is not (3 or 4))
            _pk.Version = Format == 3 ? GameVersion.S : GameVersion.D;
        change();
        _pk.Version = version;
    }

    private void SetPid(ulong pid)
    {
        _pk.PID = (uint)pid;
        if (Format <= 4)
            _pk.Gender = _pk.GetSaneGender();
    }

    private void SetSpecies(int species)
    {
        if (species == _pk.Species)
            return;
        var level = _pk.CurrentLevel;
        var ability = Format >= 3 ? AbilityIndex : 0;
        // Games before generation 4 compare the name with the species, so this has to be known before it changes. In
        // generation 1 and 2, PKHeX also takes the name of the species for a nickname if other bytes follow it.
        var nicknamed = _pk is GBPKM ? !IsSpeciesName(_pk.Nickname) : _pk.IsNicknamed;
        _pk.Species = (ushort)species;
        _pk.Form = 0;
        if (_pk is IFormArgument)
            _pk.ChangeFormArgument(0);
        _pk.CurrentLevel = level;
        _pk.Gender = _pk.GetSaneGender();
        if (Format >= 3)
            _pk.RefreshAbility(Math.Min(ability, _pk.PersonalInfo.AbilityCount - 1));
        if (!nicknamed)
            ResetNickname();
    }

    // Names

    /// <summary>Generation 1 and 2 do not store a language, so it is worked out from the name, as in PKHeX.</summary>
    private int Language => _pk is GBPKM gb
        ? gb.IsSpeciesNameMatch(Save.Language) ? Save.Language : gb.GuessedLanguage(Save.Language)
        : _pk.Language;

    /// <summary>PKHeX leaves out what a game has no character for, or ends the text there.</summary>
    private static void CheckText(string text, string stored)
    {
        if (stored.Length < text.Length)
            throw new BridgeException("invalid_value", "This game cannot store some of these characters.");
    }

    private void SetNickname(string name)
    {
        _pk.Nickname = name;
        CheckText(name, _pk.Nickname);
        if (!_pk.IsNicknamed && !IsSpeciesName(name))
            _pk.IsNicknamed = true;
    }

    private void SetNicknamed(bool value)
    {
        _pk.IsNicknamed = value;
        if (!value)
            ResetNickname();
    }

    private bool IsSpeciesName(string name)
    {
        var species = _pk.IsEgg ? (ushort)0 : _pk.Species;
        if (!SpeciesName.IsNicknamedAnyLanguage(species, name, _pk.Context))
            return true;
        // Generation 5 keeps the capital letters of names from earlier games.
        return !_pk.IsEgg && Format == 5 && species <= (int)Species.Arceus && !_pk.Gen5
            && !SpeciesName.IsNicknamedAnyLanguage(species, name, EntityContext.Gen4);
    }

    /// <summary>Gives it the name of its species, or of an egg.</summary>
    private void ResetNickname()
    {
        var language = Language;
        if (_pk.Species == 0)
            return;
        _pk.Nickname = _pk.IsEgg
            ? SpeciesName.GetEggName(language, Format)
            : SpeciesName.GetSpeciesNameGeneration(_pk.Species, language, Format);
        if (_pk is GBPKM gb && !gb.IsEgg)
            gb.SetNotNicknamed(language);
    }

    private void SetLanguage(int language)
    {
        var (nickname, trainer, nicknamed) = (_pk.Nickname, _pk.OriginalTrainerName, _pk.IsNicknamed);
        _pk.Language = language;
        // The letters can be stored differently in another language.
        _pk.OriginalTrainerName = trainer;
        if (nicknamed)
            _pk.Nickname = nickname;
        else
            ResetNickname();
    }

    // Form and gender

    private string[] GetForms()
    {
        var info = Save.Personal[_pk.Species];
        if (!FormInfo.HasFormSelection(info, _pk.Species, Format))
            return [];
        var strings = GameInfo.Strings;
        return FormConverter.GetFormList(_pk.Species, strings.types, strings.forms, GameInfo.GenderSymbolUnicode, _pk.Context);
    }

    private void AddForm(FormBuilder form, List<FormField> fields)
    {
        var forms = GetForms();
        if (forms.Length > 1)
            fields.Add(form.Choice("form", "Form", _pk.Form, FormBuilder.Items(forms.Select(name => name.Length == 0 ? "Normal" : name)), index => SetForm(index, forms)));
        if (_pk is not IFormArgument argument)
            return;

        var type = FormArgumentUtil.GetType(_pk.Species, _pk.Form, _pk.Context);
        var max = (int)FormArgumentUtil.GetFormArgumentMaxEdge(_pk.Species, _pk.Form, _pk.Context);
        switch (type)
        {
            case FormArgumentType.Named:
                fields.Add(form.Choice("formArgument", "Decoration", (int)argument.FormArgument,
                    FormBuilder.Items(FormConverter.GetFormArgumentStrings(_pk.Species)), value => _pk.ChangeFormArgument((uint)value)));
                break;
            case FormArgumentType.Raw:
                fields.Add(form.Int("formArgument", "Form counter", argument.FormArgument, 0, max, value => _pk.ChangeFormArgument((uint)value)));
                break;
            case FormArgumentType.Triple:
                fields.Add(form.Int("formDaysLeft", "Days left in this form", argument.FormArgumentRemain, 0, max, value => argument.FormArgumentRemain = (byte)value));
                fields.Add(form.Int("formDaysPassed", "Days passed in this form", argument.FormArgumentElapsed, 0, max, value => argument.FormArgumentElapsed = (byte)value));
                fields.Add(form.Int("formDaysMost", "Most days in this form", argument.FormArgumentMaximum, 0, max, value => argument.FormArgumentMaximum = (byte)value));
                break;
        }
    }

    private void SetForm(int form, string[] forms)
    {
        // Generation 6 changes these back when they go to a box.
        if (form != 0 && Format == 6 && _at.Area != SlotAccess.Party && (Species)_pk.Species is Species.Furfrou or Species.Hoopa)
            throw new BridgeException("invalid_value", $"In this game, {SlotMethods.GetSpeciesName(_pk)} only keeps this form in the party. Move it there first.");
        var (level, ability) = (_pk.CurrentLevel, Format >= 3 ? AbilityIndex : 0);
        if (_pk.Species == (int)Species.Unown && Format == 3)
            _pk.SetPIDUnown3((byte)form);
        else if (_pk.Species == (int)Species.Unown && Format == 2)
            while (_pk.Form != form)
                _pk.SetRandomIVs();
        else
            _pk.Form = (byte)form;
        _pk.CurrentLevel = level;
        if (Format >= 3)
            _pk.RefreshAbility(Math.Min(ability, _pk.PersonalInfo.AbilityCount - 1));
        if (IsGenderForm(form, forms))
            _pk.Gender = (byte)form;
        _pk.Gender = _pk.GetSaneGender();
    }

    private static bool IsGenderForm(int form, string[] forms) =>
        forms.Length == 2 && (uint)form < 2 && EntityGender.GetFromString(forms[form]) < 2;

    private void AddGender(FormBuilder form, List<FormField> fields)
    {
        ReadOnlySpan<string> names = ["Male", "Female", "None"];
        List<ComboItem> genders = [];
        var info = _pk.PersonalInfo;
        for (var i = 0; i < names.Length; i++)
        {
            if (info.IsDualGender ? i < 2 : i == info.FixedGender())
                genders.Add(new ComboItem(names[i], i));
        }
        fields.Add(form.Choice("gender", "Gender", _pk.Gender, genders, value => SetGender((byte)value)));
    }

    private void SetGender(byte gender)
    {
        if (gender == _pk.Gender)
            return;
        if (Format <= 2)
            _pk.SetAttackIVFromGender(gender);
        else if (Format <= 4 && _pk.PersonalInfo.IsDualGender)
            ChangePid(() => _pk.SetPIDGender(gender));
        _pk.Gender = gender;
        if (IsGenderForm(_pk.Form, GetForms()))
            _pk.Form = gender;
    }

    private void SetNature(int nature)
    {
        if (Format <= 4 && nature != (int)_pk.Nature)
            ChangePid(() => _pk.SetPIDNature((Nature)nature));
        _pk.Nature = (Nature)nature;
    }

    // Ability

    /// <summary>In Black and White, blue Basculin can have Reckless although it is not one of its abilities.</summary>
    private const int BasculinReckless = 3;
    private bool IsBlueBasculin => _pk is { Context: EntityContext.Gen5, Species: (ushort)Species.Basculin, Form: 1 };

    /// <summary>Which of the species' abilities it has.</summary>
    private int AbilityIndex => IsBlueBasculin && _pk.Ability == (int)Ability.Reckless && _pk is not PK5 { HiddenAbility: true } ? BasculinReckless : GetAbilityIndex(_pk);

    /// <summary>Which of the species' abilities a Pokémon has.</summary>
    internal static int GetAbilityIndex(PKM pk)
    {
        if (pk.Format >= 6)
            return AbilityVerifier.IsValidAbilityBits(pk.AbilityNumber) ? pk.AbilityNumber >> 1 : 0;
        var info = pk.PersonalInfo;
        if (pk is G3PKM pk3)
            return pk3.AbilityBit && info.AbilityCount > 1 ? 1 : 0;
        if (pk is PK5 { HiddenAbility: true })
            return 2;
        var index = info.GetIndexOfAbility(pk.Ability);
        if (index == 0 && info is IPersonalAbility12 { IsAbility12Same: true })
            return Math.Max(0, pk.PIDAbility);
        return Math.Clamp(index, 0, 2);
    }

    private void AddAbility(FormBuilder form, List<FormField> fields)
    {
        if (_pk is PA9)
        {
            // Mega Evolution has changed which abilities are possible, so PKHeX offers all of them here.
            fields.Add(form.Choice("ability", "Ability", _pk.Ability, "abilities", ability => _pk.Ability = ability));
            return;
        }
        List<string> names = [.. Lists.GetAbilities(_pk.PersonalInfo).Select(item => item.Text)];
        if (_pk is G3PKM && _pk.PersonalInfo is PersonalInfo3 { HasSecondAbility: false })
            names.RemoveRange(1, names.Count - 1);
        if (IsBlueBasculin)
            names.Add(GameInfo.Strings.Ability[(int)Ability.Reckless]);
        fields.Add(form.Choice("ability", "Ability", AbilityIndex, FormBuilder.Items(names), SetAbility));
    }

    private void SetAbility(int index)
    {
        if (index == BasculinReckless)
        {
            _pk.Ability = (int)Ability.Reckless;
            ((PK5)_pk).HiddenAbility = false;
        }
        else if (Format <= 5 && index < 2 && _pk.PIDAbility >= 0 && _pk.PIDAbility != index)
        {
            _pk.SetAbilityIndex(index);
        }
        else
        {
            _pk.RefreshAbility(index);
        }
    }

    // Eggs

    private void SetEgg(bool egg)
    {
        if (egg == _pk.IsEgg)
            return;
        var trainer = _pk.OriginalTrainerName;
        _pk.IsEgg = egg;
        if (egg)
            MakeEgg(trainer);
        else
            Hatch();
    }

    private void MakeEgg(string trainer)
    {
        _pk.OriginalTrainerFriendship = (byte)EggStateLegality.GetMinimumEggHatchCycles(_pk);
        if (Format == 3)
            _pk.OriginalTrainerName = trainer; // eggs are always Japanese, which has its own letters
        if (Format >= 4)
        {
            SetMetAsEgg(true);
            // An egg only has a met location if it was traded.
            var traded = Save.OT != _pk.OriginalTrainerName || Save.TID16 != _pk.TID16 || Save.SID16 != _pk.SID16;
            _pk.MetLocation = traded ? Locations.TradedEggLocation(Save.Generation, Save.Version) : LocationEdits.GetNoneLocation(_pk);
            _pk.MetDate = traded ? Today : null;
        }
        _pk.IsNicknamed = EggStateLegality.IsNicknameFlagSet(_pk);
        _pk.Nickname = SpeciesName.GetEggName(Language, Format);
        if (Format >= 6)
            _pk.ClearMemories();
        if (_pk is PK9)
            _pk.Version = 0; // set when it hatches
    }

    private void Hatch()
    {
        _pk.OriginalTrainerFriendship = _pk.PersonalInfo.BaseFriendship;
        if (_pk is PK9 && _pk.Version == 0)
            _pk.Version = Save.Version;
        if (Format >= 4)
        {
            if (_pk.EggLocation == LocationEdits.GetNoneLocation(_pk))
            {
                _pk.MetDate = Today;
                _pk.EggMetDate = null;
            }
            else
            {
                _pk.MetDate = _pk.EggMetDate ?? Today;
                _pk.MetLocation = EncounterSuggestion.GetSuggestedEggMetLocation(_pk);
            }
        }
        if (!_pk.IsNicknamed || _pk.Nickname == SpeciesName.GetEggName(Language, Format))
        {
            _pk.IsNicknamed = false;
            ResetNickname();
        }
    }

    private static DateOnly Today => DateOnly.FromDateTime(DateTime.Now);

    // Smaller sections

    private void AddCatchRate(FormBuilder form, PK1 pk)
    {
        var section = form.Section("Catch rate", form.Int("catchRate", "Catch rate or held item", pk.CatchRate, 0, byte.MaxValue, rate => pk.CatchRate = (byte)rate));
        section.Actions.Add(form.Action("suggestCatchRate", "Suggest", () => pk.CatchRate = (byte)CatchRateApplicator.GetSuggestedCatchRate(pk, Save)));
    }

    private void AddPokerus(FormBuilder form)
    {
        var (strain, days) = (_pk.PokerusStrain, _pk.PokerusDays);
        var state = Pokerus.IsImmune(strain, days) ? PokerusCured : Pokerus.IsInfectious(strain, days) ? PokerusInfected : PokerusNone;
        var fields = form.Section("Pokérus",
            form.Choice("pokerus", "Pokérus", state, FormBuilder.Items("None", "Infected", "Cured"), SetPokerus)).Fields;
        if (state == PokerusNone)
            return;
        fields.Add(form.Int("pokerusStrain", "Strain", strain, 1, 15, value =>
        {
            _pk.PokerusStrain = (int)value;
            _pk.PokerusDays = Math.Min(days, Pokerus.GetMaxDuration((int)value));
        }));
        if (state == PokerusInfected)
            fields.Add(form.Int("pokerusDays", "Days left", days, 1, Pokerus.GetMaxDuration(strain), value => _pk.PokerusDays = (int)value));
    }

    private void SetPokerus(int state)
    {
        _pk.PokerusStrain = state == PokerusNone ? 0 : Math.Max(1, _pk.PokerusStrain);
        _pk.PokerusDays = state == PokerusInfected ? Math.Max(1, _pk.PokerusDays) : 0;
    }

    private void AddShadow(FormBuilder form, IShadowCapture shadow)
    {
        var fields = form.Section("Shadow Pokémon",
            form.Int("shadowId", "Shadow ID", shadow.ShadowID, 0, 127, id => shadow.ShadowID = (ushort)id)).Fields;
        if (shadow.ShadowID == 0)
            return;
        var purified = _pk is CK3 ? CK3.Purified : 0;
        fields.Add(form.Bool("shadow", "Not purified yet", shadow.Purification != purified, value => shadow.Purification = value ? 1 : purified));
        fields.Add(form.Int("purification", "Heart gauge", shadow.Purification, CK3.Purified, int.MaxValue, value => shadow.Purification = (int)value));
    }
}
