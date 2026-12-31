using PKHeX.Core;

namespace PkhexBridge;

/// <summary>Mystery Gifts in the save, from SAV_Wondercard.cs.</summary>
internal sealed class GiftsForm : SaveForm
{
    /// <summary>The place that only HeartGold and SoulSilver have, for the gift of a Lock Capsule.</summary>
    private const int LockCapsule = 11;

    private readonly SaveFile _save;
    private readonly IMysteryGiftStorage _storage;
    private readonly IMysteryGiftFlags? _received;
    private readonly DataMysteryGift[] _album;
    private int _number = 1;

    public GiftsForm(SaveFile save)
    {
        _save = save;
        _storage = ((IMysteryGiftStorageProvider)save).MysteryGiftStorage;
        _received = _storage as IMysteryGiftFlags;
        _album =
        [
            .. Enumerable.Range(0, _storage.GiftCountMax).Select(_storage.GetMysteryGift),
            .. save is SAV4HGSS hgss ? (ReadOnlySpan<DataMysteryGift>)[hgss.LockCapsuleSlot] : [],
        ];
        List<PageInfo> pages = [new(Main, "Gifts")];
        if (_received is not null)
            pages.Add(new("received", "Received"));
        Pages = pages;
    }

    public override IReadOnlyList<PageInfo> Pages { get; }

    /// <summary>The records of the Let's Go games have no mark for used gifts.</summary>
    private bool HasUsed => _album[0] is not WR7;

    public override void Continue(SaveForm earlier) => _number = ((GiftsForm)earlier)._number;

    public override void Finish()
    {
        if (_storage is MysteryBlock4 block)
        {
            block.IsDeliveryManActive = _album.Any(gift => !gift.IsEmpty);
            MysteryBlock4.UpdateSlotPGT(_album, _save is SAV4HGSS);
            if (_save is SAV4HGSS hgss)
                hgss.LockCapsuleSlot = (PCD)_album[LockCapsule];
        }
        for (var i = 0; i < _storage.GiftCountMax; i++)
            _storage.SetMysteryGift(i, _album[i]);
        if (_storage is MysteryBlock5 encrypted)
            encrypted.EndAccess();
    }

    public override void Add(FormBuilder form, string page)
    {
        if (page == Main)
            AddAlbum(form);
        else if (page == "received" && _received is not null)
            AddReceived(form, _received);
        else if (page.StartsWith("gift:"))
            AddGift(form, GetNumber(page, _album.Length));
        else
            throw NoPage();
    }

    private static string? GetPicture(DataMysteryGift gift)
    {
        if (gift.IsEmpty)
            return null;
        if (gift.IsEntity)
            return SpriteName.Get(gift.Species, gift.Form, gift.IsShiny);
        return gift.IsItem ? $"item/{gift.ItemID}" : null;
    }

    private string GetPlace(int index) => _save switch
    {
        SAV4HGSS when index == LockCapsule => "Lock Capsule",
        SAV4 when index >= 8 => $"Wonder Card {index - 7}",
        SAV4 => $"Gift {index + 1}",
        _ => $"{index + 1}",
    };

    private static string Describe(DataMysteryGift gift) => gift.IsEmpty ? "Empty" : gift.CardHeader;

    private void AddAlbum(FormBuilder form)
    {
        var gifts = form.Section();
        for (var i = 0; i < _album.Length; i++)
        {
            var gift = _album[i];
            gifts.Fields.Add(FormBuilder.Link($"gift:{i}", GetPlace(i), Describe(gift) + (HasUsed && !gift.IsEmpty && gift.GiftUsed ? " (used)" : ""), GetPicture(gift)));
        }
        var tools = form.Section("Add a gift").Actions;
        tools.Add(form.ImportAction("import", "From a file", (name, data) => Put(form, Read(name, data), null)));
        if (HasUsed)
        {
            tools.Add(form.PictureAction("importQr", "From a QR code", (pixels, width, height) => Put(form, ReadQr(pixels, width, height), null)));
            var all = form.Section("All gifts").Actions;
            all.Add(form.Action("allUsed", "Mark as used", () => SetUsed(true)));
            all.Add(form.Action("allUnused", "Mark as not used", () => SetUsed(false)));
        }
    }

    private void SetUsed(bool used)
    {
        foreach (var gift in _album.Where(gift => !gift.IsEmpty))
            gift.GiftUsed = used;
    }

    private void AddGift(FormBuilder form, int index)
    {
        var gift = _album[index];
        (form.Title, form.Parent) = (GetPlace(index), Main);
        if (gift.IsEmpty)
        {
            form.Lines("", ["This place is empty."]);
        }
        else
        {
            form.Lines(gift.CardTitle.Trim(), GetLines(gift));
            if (HasUsed)
                form.Section("", form.Bool("used", "Already used", gift.GiftUsed, used => gift.GiftUsed = used));
            var others = Enumerable.Range(0, _album.Length).Where(i => i == index || CanSwap(index, i)).ToList();
            if (others.Count > 1)
                form.Section("", form.Choice("move", "Place", index, [.. others.Select(i => new ComboItem($"{GetPlace(i)}: {Describe(_album[i])}", i))], to =>
                {
                    Move(index, to);
                    form.Message = "The gifts have changed places.";
                }));
        }
        var actions = form.Section().Actions;
        actions.Add(form.ImportAction("import", "Import a file", (name, data) => Put(form, Read(name, data), index)));
        if (gift.IsEmpty)
            return;
        actions.Add(form.ExportAction("export", "Export", () => new FormFile(gift.FileName, gift.Write().ToArray())));
        if (HasUsed)
            actions.Add(form.ExportAction("exportQr", "Export as QR code", () => ExportQr(gift)));
        actions.Add(form.Action("delete", "Delete", () => Delete(index), "This gift will be deleted. It still counts as received."));
    }

    private static IReadOnlyList<string> GetLines(DataMysteryGift gift)
    {
        try
        {
            return [.. gift.GetDescription()];
        }
        catch (Exception)
        {
            return ["This gift has values that PKHeX does not know."]; // files can contain anything
        }
    }

    private FormFile ExportQr(DataMysteryGift gift)
    {
        const int eonTicket = 726;
        if (_save.Generation == 6 && gift is { IsItem: true, ItemID: eonTicket })
            throw Invalid("The game does not accept an Eon Ticket from a QR code.");
        return new FormFile(Path.ChangeExtension(gift.FileName, ".png"), QrCodes.Create(gift));
    }

    private static DataMysteryGift Read(string name, byte[] data) =>
        MysteryGift.GetMysteryGift(data, Path.GetExtension(name)) ?? ReadAny(data) ?? throw Invalid("This file is not a Mystery Gift.");

    private static DataMysteryGift? ReadAny(byte[] data) => MysteryGift.IsMysteryGift(data.Length) ? MysteryGift.GetMysteryGift(data) : null;

    private static DataMysteryGift ReadQr(byte[] pixels, int width, int height)
    {
        var message = QrCodes.Read(pixels, width, height)
            ?? throw Invalid("No QR code was found in this picture. Try one that is sharp, straight and not cut off.");
        return QrCodes.GetFile(message) is { } data && ReadAny(data) is { } gift ? gift : throw Invalid("This QR code does not contain a Mystery Gift.");
    }

    /// <summary>Puts a gift in the album. Gifts stay together, so it can end up in an earlier place.</summary>
    /// <param name="wanted">Where the user wants it, or null for the first empty place.</param>
    private void Put(FormBuilder form, DataMysteryGift gift, int? wanted)
    {
        if (!gift.IsCardCompatible(_save, out var problem))
            throw Invalid($"This gift does not work in this game. {problem}");
        var capsule = gift is PCD { IsLockCapsule: true };
        if (capsule && _save is not SAV4HGSS)
            throw Invalid("Only HeartGold and SoulSilver have a place for this gift.");

        var empty = Array.FindIndex(_album, place => place.IsEmpty && place.Type == gift.Type);
        // In generation 4, a gift with a Wonder Card can also be stored without it.
        if (empty is < 0 or LockCapsule && wanted is null && gift is PCD { CanConvertToPGT: true })
            empty = Array.FindIndex(_album, place => place.IsEmpty && place is PGT);
        if (empty == LockCapsule && !capsule)
            empty = -1;
        var index = capsule ? LockCapsule : empty >= 0 && (wanted is null || empty < wanted) ? empty : wanted ?? throw Invalid("There is no empty place left for this gift.");

        if (gift is PCD { CanConvertToPGT: true } card && _album[index] is PGT)
            gift = card.Gift;
        if (gift.Type != _album[index].Type)
            throw Invalid($"This place is for another kind of gift: {_album[index].Type}, not {gift.Type}.");
        if (!capsule && _save is SAV4HGSS && index == LockCapsule)
            throw Invalid("This place is only for the Lock Capsule.");
        _album[index] = gift.Clone();
        if (_received is not null && (uint)gift.CardID < (uint)_received.MysteryGiftReceivedFlagMax)
            _received.SetMysteryGiftReceivedFlag(gift.CardID, true);
        if (index != wanted)
            form.Message = $"The gift is in place {GetPlace(index)}.";
    }

    private void Delete(int index)
    {
        _album[index].Clear();
        // Move it behind the other gifts of its kind.
        for (var i = index; i + 1 < _album.Length && !_album[i + 1].IsEmpty && CanSwap(i, i + 1); i++)
            (_album[i], _album[i + 1]) = (_album[i + 1], _album[i]);
    }

    private bool CanSwap(int a, int b) =>
        a != b && _album[a].Type == _album[b].Type && (_save is not SAV4HGSS || (a != LockCapsule && b != LockCapsule));

    private void Move(int from, int to)
    {
        if (from == to)
            return;
        (_album[from], _album[to]) = (_album[to], _album[from]);
        // No gaps: a gift swapped with an empty place goes to the first empty one of its kind.
        var kind = Enumerable.Range(0, _album.Length).Where(i => i == to || CanSwap(i, to)).ToList();
        var gifts = kind.Select(i => _album[i]).OrderBy(gift => gift.IsEmpty).ToList();
        for (var i = 0; i < kind.Count; i++)
            _album[kind[i]] = gifts[i];
    }

    private void AddReceived(FormBuilder form, IMysteryGiftFlags flags)
    {
        var last = flags.MysteryGiftReceivedFlagMax - 1;
        var section = form.Section("Any gift",
            form.Int("number", "Number of the gift", _number, 1, last, number =>
            {
                _number = (int)number;
                form.OnlyView = true;
            }),
            form.Bool("numberReceived", $"Gift {_number} was received", flags.GetMysteryGiftReceivedFlag(_number), on => flags.SetMysteryGiftReceivedFlag(_number, on)));
        var received = Enumerable.Range(1, last).Where(flags.GetMysteryGiftReceivedFlag).ToList();
        if (received.Count > 0)
        {
            section.Actions.Add(form.Action("forgetAll", "Forget all", () => received.ForEach(number => flags.SetMysteryGiftReceivedFlag(number, false)),
                "The game will accept gifts again that it has already received."));
        }
        var list = form.Section(received.Count == 0 ? "No gift was received" : "Received gifts");
        foreach (var number in form.Find(received, number => $"{number:0000}"))
            list.Fields.Add(form.Bool($"received{number}", $"{number:0000}", true, on => flags.SetMysteryGiftReceivedFlag(number, on)));
    }
}
