using PKHeX.Core;

namespace PkhexBridge;

/// <summary>Mail with the party and in the mailbox, from SAV_MailBox.cs.</summary>
internal sealed class MailForm : SaveForm
{
    /// <summary>Before generation 4, party Pokémon and their mail are stored apart.</summary>
    private const int PartyPlaces = 6;
    private const int MailboxPlaces2 = 10;
    private const int MailboxPlaces45 = 20;

    /// <summary>Species in generation 4 mail are numbers of icons, which start with other pictures.</summary>
    private const int FirstIcon4 = 7;
    private const int UnownIcon3 = 30000;
    private const byte NoType45 = 0xFF;

    private static readonly IReadOnlyList<ComboItem> Genders = FormBuilder.Items("Male", "Female");

    private readonly SaveFile _save;
    private readonly int _held;
    private readonly int _count;
    private readonly ushort[] _items;
    private readonly string[] _itemNames;
    private readonly IReadOnlyList<ComboItem> _types;

    /// <summary>What empty mail of generations 4 and 5 says about its author.</summary>
    private readonly (byte Language, byte Version) _blank;

    public MailForm(SaveFile save)
    {
        _save = save;
        (_held, _count) = save switch
        {
            SAV2 => (PartyPlaces, PartyPlaces + MailboxPlaces2),
            SAV2Stadium => (SAV2Stadium.MailboxHeldMailCount, SAV2Stadium.MailboxHeldMailCount + SAV2Stadium.MailboxMailCount),
            SAV3 => (PartyPlaces, PartyPlaces + MailboxPlaces2),
            _ => (save.PartyCount, save.PartyCount + MailboxPlaces45),
        };
        _items = save.Generation switch
        {
            2 => [0x9E, 0xB5, 0xB6, 0xB7, 0xB8, 0xB9, 0xBA, 0xBB, 0xBC, 0xBD],
            3 => [.. Enumerable.Range(121, 12).Select(item => (ushort)item)],
            _ => [.. Enumerable.Range(137, 12).Select(item => (ushort)item)],
        };
        _itemNames = GameInfo.Strings.GetItemStrings(save.Context, save.Version);
        _types =
        [
            new("None", IsModern ? NoType45 : 0),
            .. _items.Select((item, index) => new ComboItem(_itemNames[item], IsModern ? index : item)),
        ];
        if (IsModern)
            _blank = Read(_count - 1) is var last ? (last.AuthorLanguage, last.AuthorVersion) : default;
    }

    private bool IsModern => _save.Generation >= 4;
    private int PartyCount => _save.HasParty ? _save.PartyCount : 0;
    private bool IsMail(int item) => _items.Contains((ushort)item);

    private MailDetail Read(int index) => _save switch
    {
        SAV2 gsc => new Mail2(gsc, index),
        SAV2Stadium stadium => new Mail2(stadium, index),
        SAV3 gba => gba.LargeBlock.GetMail(index),
        SAV4 when index < _held => new Mail4(((PK4)_save.GetPartySlotAtIndex(index)).HeldMail.ToArray()),
        SAV4 sinnoh => sinnoh.GetMail(index - _held),
        SAV5 when index < _held => new Mail5(((PK5)_save.GetPartySlotAtIndex(index)).HeldMail.ToArray()),
        SAV5 bw => bw.GetMail(index - _held),
        _ => throw NoPage(),
    };

    private void Write(int index, MailDetail mail)
    {
        switch (_save)
        {
            case SAV3 gba:
                gba.LargeBlock.SetMail(index, (Mail3)mail);
                break;
            case SAV4 sinnoh:
                WriteTo(mail.CopyTo, index < _held ? (PK4)_save.GetPartySlotAtIndex(index) : new PK4(), pk => pk.HeldMail, () => sinnoh.General[sinnoh.GetMailOffset(index - _held)..]);
                break;
            case SAV5 bw:
                WriteTo(mail.CopyTo, index < _held ? (PK5)_save.GetPartySlotAtIndex(index) : new PK5(), pk => pk.HeldMail, () => bw.Data[SAV5.GetMailOffset(index - _held)..]);
                break;
            default:
                mail.CopyTo(_save); // it knows its own place
                break;
        }

        void WriteTo<T>(Action<T> copy, T pk, GetBytes<T> getMail, GetPlace getPlace) where T : PKM
        {
            copy(pk);
            if (index < _held)
                SetParty(index, pk);
            else
                getMail(pk).CopyTo(getPlace());
        }
    }

    private delegate Span<byte> GetBytes<in T>(T pk);
    private delegate Span<byte> GetPlace();

    private void SetParty(int index, PKM pk)
    {
        pk.RefreshChecksum();
        _save.SetPartySlotAtIndex(pk, index, EntityImportSettings.Verbatim);
    }

    /// <summary>How many letters are in the mailbox. Only generation 2 counts them.</summary>
    private byte Size
    {
        get => _save.Data[SizeOffset];
        set => _save.Data[SizeOffset] = value;
    }

    private int SizeOffset => _save is SAV2 ? Mail2.GetMailboxOffset(_save.Language) : Mail2.GetMailboxOffsetStadium2(_save.Language);

    public override void Finish()
    {
        if (_save is not SAV2)
            return;
        // The game keeps a second copy of both parts.
        const int start = 0x600;
        var size = Mail2.GetMailSize(_save.Language);
        Duplicate(start, size * PartyPlaces);
        Duplicate(start + (size * PartyPlaces * 2), (size * MailboxPlaces2) + 1);

        void Duplicate(int offset, int length) => _save.Data.Slice(offset, length).CopyTo(_save.Data[(offset + length)..]);
    }

    public override void Add(FormBuilder form, string page)
    {
        if (page == Main)
            AddList(form);
        else if (page.StartsWith("mail:"))
            AddMail(form, GetNumber(page, _count));
        else
            throw NoPage();
    }

    private string Describe(MailDetail mail)
    {
        if (mail.IsEmpty == true)
            return "Empty";
        var type = _types.FirstOrDefault(type => type.Value == mail.MailType)?.Text ?? "Unknown mail";
        return GetAuthor(mail) is { Length: > 0 } author ? $"{type} from {author}" : type;
    }

    private void AddList(FormBuilder form)
    {
        var problems = GetProblems();
        if (problems.Count > 0)
            form.Lines("What does not fit together", problems);
        AddParty(form);

        var held = _held == 0 ? null : form.Section(_save is SAV2Stadium ? "Held by Pokémon" : "With the party");
        for (var i = 0; i < _held; i++)
            held!.Fields.Add(FormBuilder.Link($"mail:{i}", $"Mail {i + 1}", Describe(Read(i))));
        var box = form.Section("Mailbox");
        var shown = _count - _held;
        if (_save.Generation == 2)
        {
            var most = shown;
            shown = Math.Min(shown, Size);
            box.Fields.Add(form.Int("size", "Number of letters", Size, 0, most, size => Size = (byte)size));
        }
        for (var i = 0; i < shown; i++)
            box.Fields.Add(FormBuilder.Link($"mail:{_held + i}", $"Letter {i + 1}", Describe(Read(_held + i))));
    }

    private void AddParty(FormBuilder form)
    {
        if (PartyCount == 0)
            return;
        var party = form.Section("Party");
        for (var i = 0; i < PartyCount; i++)
        {
            var slot = i;
            var pk = _save.GetPartySlotAtIndex(i);
            var item = IsMail(pk.HeldItem) ? _itemNames[pk.HeldItem] : "No mail";
            var name = $"{i + 1}. {SlotMethods.GetSpeciesName(pk)}";
            if (pk is PK3 gba && IsMail(pk.HeldItem))
            {
                party.Fields.Add(form.Int($"held{i}", $"{name}: {item}, number of its mail", gba.HeldMailID + 1, 0, PartyPlaces, number =>
                {
                    gba.HeldMailID = (sbyte)(number - 1);
                    SetParty(slot, gba);
                }, "0 for none"));
            }
            else
            {
                party.Fields.Add(FormBuilder.Info($"held{i}", name, item));
            }
        }
    }

    private void AddMail(FormBuilder form, int index)
    {
        var mail = Read(index);
        var place = index < _held ? $"Mail {index + 1}" : $"Letter {index - _held + 1}";
        (form.Title, form.Parent) = (place, Main);

        form.Section("", form.Choice("type", "Mail", mail.MailType, _types, type => Change(m => m.MailType = type)));
        var author = form.Section("Author",
            form.Text("author", "Name", GetAuthor(mail), _save.MaxStringLengthTrainer, name => Change(m =>
            {
                if (m is Mail3 && GetAuthor(m).Length == 0)
                    m.AuthorLanguage = (byte)(_save is SAV3 { Japanese: true } ? LanguageID.Japanese : LanguageID.English);
                m.AuthorName = name;
            }), SpecialText.GetCharacters(_save.Context)),
            form.Int("tid", "Trainer ID", mail.AuthorTID, 0, ushort.MaxValue, id => Change(m => m.AuthorTID = (ushort)id))).Fields;
        if (_save.Generation >= 3)
            author.Add(form.Int("sid", "Secret ID", mail.AuthorSID, 0, ushort.MaxValue, id => Change(m => m.AuthorSID = (ushort)id)));
        AddLanguage(form, author, mail, language => Change(m =>
        {
            var name = GetAuthor(m);
            m.AuthorLanguage = (byte)language;
            if (m is Mail3)
                m.AuthorName = name; // its letters are what shows the language
        }));
        if (IsModern)
        {
            author.Add(form.Choice("version", "Game", mail.AuthorVersion, [.. GameInfo.Sources.VersionDataSource.Where(game => ((GameVersion)game.Value).Context == _save.Context)],
                version => Change(m => m.AuthorVersion = (byte)version)));
            author.Add(form.Choice("gender", "Gender", mail.AuthorGender & 1, Genders, gender => Change(m => m.AuthorGender = (byte)((m.AuthorGender & 0xFE) | gender))));
        }
        AddPictures(form, mail, Change);
        AddMessage(form, mail, Change);
        AddActions(form, index);

        void Change(Action<MailDetail> change)
        {
            change(mail);
            Write(index, mail);
        }
    }

    private void AddLanguage(FormBuilder form, List<FormField> fields, MailDetail mail, Action<int> set)
    {
        // Older mail only shows which letters the author's game had.
        Func<LanguageID, bool> isPossible = _save.Generation switch
        {
            2 when _save.Language is (int)LanguageID.Japanese or (int)LanguageID.Korean => _ => false,
            2 => language => language is LanguageID.English or LanguageID.French or LanguageID.German or LanguageID.Italian or LanguageID.Spanish,
            3 => language => language is LanguageID.English or LanguageID.Japanese,
            _ => _ => true,
        };
        var languages = GameInfo.LanguageDataSource(_save.Generation, _save.Context).Where(language => isPossible((LanguageID)language.Value)).ToList();
        if (languages.Count > 0 && (mail is not Mail3 || GetAuthor(mail).Length > 0))
            fields.Add(form.Choice("language", "Language", mail.AuthorLanguage, languages, set));
    }

    /// <summary>Generation 3 fills short names with spaces.</summary>
    private static string GetAuthor(MailDetail mail) => mail is Mail3 ? mail.AuthorName.TrimEnd() : mail.AuthorName;

    private void AddPictures(FormBuilder form, MailDetail mail, Action<Action<MailDetail>> change)
    {
        switch (mail)
        {
            case Mail2:
                form.Section("Picture", form.Choice("species0", "Pokémon", mail.AppearPKM, "species", species => change(m => m.AppearPKM = (ushort)species)));
                break;
            case Mail3:
                form.Section("Picture", form.Choice("species0", "Pokémon", mail.AppearPKM, GetIcons3(), icon => change(m => m.AppearPKM = (ushort)icon)));
                break;
            case Mail4 sinnoh:
                var section = form.Section("Pictures");
                for (var i = 0; i < 3; i++)
                {
                    var place = i;
                    var icon = sinnoh.GetAppearSpecies(i);
                    var species = icon is ushort.MaxValue or < FirstIcon4 ? 0 : icon - FirstIcon4;
                    section.Fields.Add(form.Choice($"species{i}", $"Pokémon {i + 1}", species, "species", chosen =>
                        change(m => ((Mail4)m).SetAppearSpecies(place, (ushort)(chosen == 0 ? 0 : chosen + FirstIcon4)))));
                }
                break;
            case Mail5 bw:
                var values = form.Section("Other values");
                for (var i = 0; i < 3; i++)
                {
                    var place = i;
                    values.Fields.Add(form.Int($"misc{i}", $"Value {i + 1}", bw.GetMisc(i), 0, ushort.MaxValue, value => change(m => ((Mail5)m).SetMisc(place, (int)value))));
                }
                values.Fields.Add(form.Int("ending", "End of the message", bw.MessageEnding, 0, ushort.MaxValue, value => change(m => ((Mail5)m).MessageEnding = (ushort)value)));
                break;
        }
    }

    /// <summary>This generation has numbers of its own for species, and one picture for each letter of Unown.</summary>
    private List<ComboItem> GetIcons3()
    {
        List<ComboItem> icons = [];
        for (ushort species = 1; species <= _save.MaxSpeciesID; species++)
        {
            var name = GameInfo.Strings.specieslist[species];
            if (species != (int)Species.Unown)
                icons.Add(new ComboItem(name, SpeciesConverter.GetInternal3(species)));
            else
                icons.AddRange("ABCDEFGHIJKLMNOPQRSTUVWXYZ!?".Select((letter, i) => new ComboItem($"{name} ({letter})", UnownIcon3 + i)));
        }
        return [.. icons.OrderBy(icon => icon.Text, StringComparer.CurrentCulture)];
    }

    private void AddMessage(FormBuilder form, MailDetail mail, Action<Action<MailDetail>> change)
    {
        if (mail is Mail2)
        {
            var (first, second, typed) = (mail.GetMessage(false), mail.GetMessage(true), mail.UserEntered);
            const int length = 16;
            form.Section("Message",
                form.Text("line0", "Line 1", first, length, text => change(m => m.SetMessage(text, second, typed))),
                form.Text("line1", "Line 2", second, length, text => change(m => m.SetMessage(first, text, typed))),
                form.Bool("typed", "Written by a player", typed, on => change(m =>
                {
                    if (!on)
                        m.SetMessage(new string(' ', length * 2), "", false); // the end of the first line would still show a player's mail
                    m.SetMessage(first, second, on);
                }), disabled: mail.MailType == 0));
            return;
        }
        var words = IsModern ? 4 : 3;
        var table = form.Table("Message, as numbers of words", [.. Enumerable.Range(1, words).Select(i => $"{i}")]);
        for (var i = 0; i < 3; i++)
        {
            var line = i;
            table.Rows.Add(new FormRow($"Line {i + 1}", [.. Enumerable.Range(0, words).Select(word =>
                form.Int($"word{line}{word}", $"Line {line + 1}, number {word + 1}", mail.GetMessage(line, word), 0, ushort.MaxValue, value => change(m => m.SetMessage(line, word, (ushort)value))))]));
        }
    }

    private void AddActions(FormBuilder form, int index)
    {
        var actions = form.Section().Actions;
        if (!IsModern)
        {
            var (first, last) = index < _held ? (0, _held - 1) : (_held, _count - 1);
            actions.Add(index == first ? FormBuilder.NoAction("up", "Swap with the one before") : form.Action("up", "Swap with the one before", () => Swap(index, index - 1)));
            actions.Add(index == last ? FormBuilder.NoAction("down", "Swap with the next one") : form.Action("down", "Swap with the next one", () => Swap(index, index + 1)));
        }
        actions.Add(form.Action("delete", "Delete", () => Delete(index), "This mail will be deleted."));
        if (GetHolders(index).Count > 0)
        {
            actions.Add(form.Action("deleteHeld", "Delete and take it from its Pokémon", () =>
            {
                foreach (var slot in GetHolders(index))
                {
                    var pk = _save.GetPartySlotAtIndex(slot);
                    pk.HeldItem = 0;
                    if (pk is PK3 gba)
                        gba.HeldMailID = -1;
                    SetParty(slot, pk);
                }
                Delete(index);
            }, "This mail will be deleted and its Pokémon will hold nothing."));
        }
    }

    /// <summary>The party Pokémon that hold this mail.</summary>
    private List<int> GetHolders(int index) => index >= _held || _save is SAV2Stadium ? [] : [.. Enumerable.Range(0, PartyCount).Where(slot =>
    {
        var pk = _save.GetPartySlotAtIndex(slot);
        return IsMail(pk.HeldItem) && (pk is PK3 gba ? gba.HeldMailID == index : slot == index);
    })];

    private void Delete(int index)
    {
        switch (_save)
        {
            case SAV4:
                Write(index, new Mail4(_blank.Language, _blank.Version)); // its SetBlank would leave Grass Mail
                break;
            case SAV5:
                Write(index, new Mail5(_blank.Language, _blank.Version));
                break;
            default:
                var mail = Read(index);
                mail.SetBlank();
                Write(index, mail);
                break;
        }
    }

    private void Swap(int a, int b)
    {
        if (_save is SAV3)
        {
            var (first, second) = (Read(a), Read(b));
            Write(a, second);
            Write(b, first);
            return;
        }
        var size = Mail2.GetMailSize(_save.Language);
        var left = _save.Data.Slice(GetOffset2(a), size);
        var right = _save.Data.Slice(GetOffset2(b), size);
        var copy = left.ToArray();
        right.CopyTo(left);
        copy.CopyTo(right);
    }

    private int GetOffset2(int index)
    {
        var size = Mail2.GetMailSize(_save.Language);
        if (index >= _held)
            return SizeOffset + 1 + ((index - _held) * size);
        return (index * size) + (_save is SAV2 ? 0x600 : SAV2Stadium.MailboxHeldBlockOffset(_save.Language) + 2);
    }

    /// <summary>What the game would find odd.</summary>
    private List<string> GetProblems()
    {
        List<string> problems = [];
        for (var i = 0; i < PartyCount; i++)
        {
            var pk = _save.GetPartySlotAtIndex(i);
            var name = $"Party Pokémon {i + 1}";
            if (pk is PK3 gba)
            {
                if (IsMail(pk.HeldItem) ? gba.HeldMailID is < 0 or >= PartyPlaces : gba.HeldMailID != -1)
                    problems.Add($"{name} has a wrong number of its mail.");
                else if (IsMail(pk.HeldItem) && Read(gba.HeldMailID).IsEmpty == true)
                    problems.Add($"{name} holds mail that is empty.");
            }
            else if (IsMail(pk.HeldItem) && Read(i).IsEmpty == true)
            {
                problems.Add($"{name} holds mail that is empty.");
            }
            else if (!IsMail(pk.HeldItem) && _save.Generation != 5 && Read(i).IsEmpty == false)
            {
                problems.Add($"There is mail for {name}, but it does not hold any."); // generation 5 leaves copies behind
            }
        }
        if (_save is SAV3)
        {
            var holders = Enumerable.Range(0, PartyCount).Select(i => (int)((PK3)_save.GetPartySlotAtIndex(i)).HeldMailID).ToList();
            for (var i = 0; i < PartyPlaces; i++)
            {
                var count = holders.Count(id => id == i);
                if (count > 1)
                    problems.Add($"Several Pokémon hold mail {i + 1}.");
                else if (count == 0 && Read(i).IsEmpty == false)
                    problems.Add($"No Pokémon holds mail {i + 1}.");
            }
        }
        for (var i = 0; i < _count; i++)
        {
            if (Read(i).IsEmpty is null)
                problems.Add($"{(i < _held ? $"Mail {i + 1}" : $"Letter {i - _held + 1}")} is of a kind that does not exist.");
        }
        return problems;
    }
}
