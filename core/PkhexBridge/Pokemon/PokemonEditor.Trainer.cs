using PKHeX.Core;

namespace PkhexBridge;

internal sealed partial class PokemonEditor
{
    private void AddTrainer(FormBuilder form)
    {
        var characters = SpecialText.GetCharacters(_pk.Context);
        var original = form.Section("Original trainer",
            form.Text("ot", "Name", _pk.OriginalTrainerName, _pk.MaxStringLengthTrainer, SetTrainerName, characters));
        if (Format >= 2)
            original.Fields.Add(form.Choice("otGender", "Gender", _pk.OriginalTrainerGender & 1, TrainerGenders, gender => _pk.OriginalTrainerGender = (byte)gender));
        AddTrainerId(form, original.Fields);
        original.Actions.Add(form.Action("useTrainer", "Use the trainer of this save", UseTrainer));

        if (Format >= 6)
            AddHandler(form, characters);
        if (_pk is IHomeTrack home)
            form.Section("HOME", form.Hex("homeTracker", "Tracker", home.Tracker, 16, value => home.Tracker = value));
        if (Format >= 3 && _pk.ExtraBytes.Length > 0)
            AddExtraBytes(form);
    }

    private static readonly IReadOnlyList<ComboItem> TrainerGenders = FormBuilder.Items("Male", "Female");

    private void AddTrainerId(FormBuilder form, List<FormField> fields)
    {
        var (tid, sid) = (_pk.DisplayTID, _pk.DisplaySID);
        if (_pk.TrainerIDDisplayFormat == TrainerIDFormat.SixDigit)
        {
            // Both numbers together are one 32-bit number, so not every combination exists.
            const uint million = 1_000_000;
            fields.Add(form.Int("tid", "Trainer ID", tid, 0, Math.Min(million - 1, uint.MaxValue - (sid * million)), SetTid));
            fields.Add(form.Int("sid", "Secret ID", sid, 0, (uint.MaxValue - tid) / million, SetSid));
            return;
        }
        fields.Add(form.Int("tid", "Trainer ID", tid, 0, ushort.MaxValue, SetTid));
        if (Format >= 3)
            fields.Add(form.Int("sid", "Secret ID", sid, 0, ushort.MaxValue, SetSid));
    }

    private void SetTrainerName(string name)
    {
        (_pk.OriginalTrainerName, _trainerChanged) = (name, true);
        CheckText(name, _pk.OriginalTrainerName);
    }

    private void SetTid(long id) => (_pk.DisplayTID, _trainerChanged) = ((uint)id, true);
    private void SetSid(long id) => (_pk.DisplaySID, _trainerChanged) = ((uint)id, true);

    private void UseTrainer()
    {
        _trainerChanged = true;
        _pk.OriginalTrainerName = Save.OT;
        _pk.OriginalTrainerGender = (byte)(Save.Gender & 1);
        _pk.ID32 = Save.ID32;
        if (Format >= 3 && Save.Version.IsValidSavedVersion())
            SetVersion((int)Save.Version);
        if (_pk is not GBPKM)
            SetLanguage(Save.Language > 0 ? Save.Language : (int)LanguageID.English);
        if (Save is IRegionOriginReadOnly from && _pk is IRegionOrigin to)
            (to.ConsoleRegion, to.Country, to.Region) = (from.ConsoleRegion, from.Country, from.Region);
        // The characters after the name are visible in some trades, so copy those too.
        switch (_pk, Save)
        {
            case (PK1 pk, SAV1 save): save.OriginalTrainerTrash.CopyTo(pk.OriginalTrainerTrash); break;
            case (PK2 pk, SAV2 save): save.OriginalTrainerTrash.CopyTo(pk.OriginalTrainerTrash); break;
        }
    }

    private void AddHandler(FormBuilder form, IReadOnlyList<FormOption>? characters)
    {
        var name = _pk.HandlingTrainerName;
        var section = form.Section("Latest other trainer", form.Text("ht", "Name", name, _pk.MaxStringLengthTrainer, SetHandlerName, characters));
        // Without a name, the games treat it as never traded and keep nothing else.
        if (name.Length > 0)
            section.Fields.Add(form.Choice("htGender", "Gender", _pk.HandlingTrainerGender & 1, TrainerGenders, gender => _pk.HandlingTrainerGender = (byte)gender));
        if (_pk is IHandlerLanguage language && (name.Length > 0 || _pk is PK9 or PA9)) // gifts have it too
        {
            List<ComboItem> languages = [new("None", 0), .. Lists.Languages.Where(item => item.Value != 0)];
            section.Fields.Add(form.Choice("htLanguage", "Language", language.HandlingTrainerLanguage, languages, value => language.HandlingTrainerLanguage = (byte)value));
        }
        if (name.Length > 0)
        {
            section.Fields.Add(form.Int("htFriendship", "Friendship", _pk.HandlingTrainerFriendship, 0, byte.MaxValue, value => _pk.HandlingTrainerFriendship = (byte)value));
            section.Fields.Add(form.Choice("handler", "Who has it now", _pk.CurrentHandler,
                FormBuilder.Items("Original trainer", "Latest other trainer"), handler => (_pk.CurrentHandler, _handlerChanged) = ((byte)handler, true)));
        }
        section.Actions.Add(form.Action("useHandler", "Use the trainer of this save", () =>
        {
            SetHandlerName(Save.OT);
            _pk.HandlingTrainerGender = (byte)(Save.Gender & 1);
            _pk.CurrentHandler = 1;
            if (_pk is IHandlerLanguage handler)
                handler.HandlingTrainerLanguage = (byte)Save.Language;
        }));
    }

    private void SetHandlerName(string name)
    {
        _pk.HandlingTrainerName = name;
        CheckText(name, _pk.HandlingTrainerName);
        _handlerChanged = true;
        if (name.Length == 0)
            _pk.CurrentHandler = 0;
    }

    private void AddExtraBytes(FormBuilder form)
    {
        var fields = form.Section("Unused bytes").Fields;
        foreach (var offset in _pk.ExtraBytes)
        {
            int at = offset;
            if (ShowsEncryption(at))
                continue;
            fields.Add(form.Hex($"byte{at:X}", $"Byte {at:X3}", _pk.Data[at], 2, value => _pk.Data[at] = (byte)value));
        }
    }

    /// <summary>PKHeX takes data with something else than zero here for encrypted.</summary>
    private bool ShowsEncryption(int offset) => _pk switch
    {
        { Format: 4 or 5 } => offset is >= 0x64 and < 0x68,
        { Format: 6 or 7 } => (offset & ~1) is 0x58 or 0xC8,
        PA8 => (offset & ~1) is 0x78 or 0x128,
        { Format: >= 8 } => (offset & ~1) is 0x70 or 0x110,
        _ => false,
    };

    // Special text

    /// <summary>What to hide behind the names, which games leave there when a longer name is replaced.</summary>
    private (int Species, int Language, int Generation) _layer;

    private delegate Span<byte> GetTrash(PKM pk);

    private void AddSpecialText(FormBuilder form)
    {
        if (_layer.Generation == 0)
            _layer = (_pk.Species, Lists.Languages.Any(item => item.Value == Language) ? Language : (int)LanguageID.English, Format);
        var characters = SpecialText.GetCharacters(_pk.Context);
        AddTrash(form, "nickname", "Nickname", _pk.Nickname, _pk.MaxStringLengthNickname, SetNickname, pk => pk.NicknameTrash, characters);
        AddTrash(form, "ot", "Original trainer", _pk.OriginalTrainerName, _pk.MaxStringLengthTrainer, SetTrainerName, pk => pk.OriginalTrainerTrash, characters);
        if (_pk.HandlingTrainerTrash.Length > 0)
            AddTrash(form, "ht", "Latest other trainer", _pk.HandlingTrainerName, _pk.MaxStringLengthTrainer, SetHandlerName, pk => pk.HandlingTrainerTrash, characters);

        form.Section("Earlier name to hide behind the text",
            form.Choice("layerSpecies", "Species", _layer.Species, "allSpecies", species => _layer.Species = species),
            form.Choice("layerLanguage", "Language", _layer.Language, Lists.Languages, language => _layer.Language = language),
            form.Int("layerGeneration", "Generation", _layer.Generation, 1, Latest.Generation, generation => _layer.Generation = (int)generation));
    }

    private void AddTrash(FormBuilder form, string id, string label, string text, int maxLength, Action<string> set, GetTrash get, IReadOnlyList<FormOption>? characters)
    {
        var trash = get(_pk);
        var length = trash.Length;
        var section = form.Section(label,
            form.Text(id, "Text", text, maxLength, set, characters),
            form.Bytes($"{id}Bytes", "Stored bytes", Convert.ToHexString(trash), length * 2, hex => Convert.FromHexString(hex).CopyTo(get(_pk))));
        section.Actions.Add(form.Action($"{id}Clear", "Clear what is behind the text", () => get(_pk)[Encode(text, length).Length..].Clear()));
        section.Actions.Add(form.Action($"{id}Layer", "Hide the earlier name", () => HideName(get(_pk), text)));
    }

    /// <summary>The bytes of a text, including the end mark.</summary>
    private byte[] Encode(string text, int length)
    {
        var buffer = new byte[length];
        var written = _pk.SetString(buffer, text, text.Length, StringConverterOption.None);
        return buffer[..Math.Min(written, length)];
    }

    private void HideName(Span<byte> trash, string text)
    {
        var name = SpeciesName.GetSpeciesNameGeneration((ushort)_layer.Species, _layer.Language, (byte)_layer.Generation);
        var hidden = Encode(name, trash.Length);
        var visible = Encode(text, trash.Length).Length;
        if (hidden.Length <= visible)
            throw new BridgeException("invalid_value", $"{name} is not longer than the text, so nothing of it would be left.");
        hidden.AsSpan(visible).CopyTo(trash[visible..]);
    }
}
