using PKHeX.Core;

namespace PkhexBridge;

internal sealed record ImportFileArgs(int Save, string Name);
internal sealed record ImportTextArgs(int Save, string Text);
internal sealed record ImportPictureArgs(int Save, string Name, int Width, int Height);

/// <param name="At">The slot it is for, or null for the first empty one.</param>
internal sealed record ImportEditArgs(int Save, int Item, SlotRef? At = null);

/// <param name="Mode">One of the constants in <see cref="ImportMethods"/>.</param>
/// <param name="Box">Where to start.</param>
internal sealed record ImportStoreArgs(int Save, string Mode, int Box);

/// <param name="Boxes">Set if this is the content of 1 box or of all boxes, which can also be put back as it was.</param>
internal sealed record ImportState(IReadOnlyList<ImportEntry> Items, int? Boxes = null);

internal sealed record ImportEntry(string Source, PokemonInfo? Pokemon, string? Problem, IReadOnlyList<string> Notes);

/// <param name="Skipped">How many did not fit.</param>
internal sealed record ImportStored(SaveInfo Save, int Count, int Skipped);

internal sealed record LinkArgs(string Text);

/// <param name="Url">Where the text of the team is. Null if this is not a link to a team.</param>
internal sealed record TeamLink(string? Url);

/// <summary>Brings in Pokémon from outside. They collect in a list first, so the user can see what will happen.</summary>
internal static class ImportMethods
{
    /// <summary>Only use empty slots.</summary>
    private const string Empty = "empty";

    /// <summary>Delete everything from the box on first.</summary>
    private const string Clear = "clear";

    /// <summary>Put the content of boxes back exactly as it was, gaps included.</summary>
    private const string Exact = "exact";

    public static void Register(MethodTable methods)
    {
        var json = BridgeJson.Default;
        methods.Add("import.file", json.ImportFileArgs, json.ResultImportState, (args, data) => Add(args.Save, list => list.AddFile(args.Name, data)));
        methods.Add("import.text", json.ImportTextArgs, json.ResultImportState, (args, _) => Add(args.Save, list => list.AddText(args.Text)));
        methods.Add("import.picture", json.ImportPictureArgs, json.ResultImportState, (args, data) => Add(args.Save, list => AddPicture(list, args, data)));
        methods.Add("import.clear", json.SaveArgs, json.ResultNothing, (args, _) =>
        {
            Sessions.Get(args.Save).Import = null;
            return new Nothing();
        });
        methods.Add("import.store", json.ImportStoreArgs, json.ResultImportStored, (args, _) => Store(args));
        methods.Add("import.edit", json.ImportEditArgs, json.ResultPokemonChanged, (args, _) => Edit(args));
        methods.Add("import.link", json.LinkArgs, json.ResultTeamLink, (args, _) => new TeamLink(FindLink(args.Text)));
        methods.Add("import.reply", json.LinkArgs, json.ResultTeamText, (args, _) => new TeamText(ReadReply(args.Text)));
    }

    private static ImportState Add(int save, Action<ImportList> add)
    {
        var session = Sessions.Get(save);
        session.Activate();
        var list = session.Import ??= new ImportList(session);
        add(list);
        return new ImportState([.. list.Items.Select(item => Describe(session, item))], list.Slots is { } slots ? (slots.Length == session.Save.SlotCount ? session.Save.BoxCount : 1) : null);
    }

    private static ImportEntry Describe(Session session, ImportItem item) => new(
        item.Source,
        item.Pokemon is { } pk ? SlotMethods.Describe(session.Save, pk, new LegalityAnalysis(pk, session.Save.Personal).Valid) : null,
        item.Problem, item.Notes);

    private static void AddPicture(ImportList list, ImportPictureArgs args, byte[] pixels)
    {
        if (args.Width <= 0 || args.Height <= 0 || (long)args.Width * args.Height != pixels.Length)
            throw new BridgeException("bad_request", "The size of the picture is wrong.");
        if (QrCodes.Read(pixels, args.Width, args.Height) is { } message)
            list.AddMessage(args.Name, message);
        else
            list.AddProblem(args.Name, "No QR code was found in this picture. Try one that is sharp, straight and not cut off.");
    }

    private static ImportList Get(Session session) => session.Import ?? throw new BridgeException("no_import", "There is nothing to import.");

    private static PokemonChanged Edit(ImportEditArgs args)
    {
        var session = Sessions.Get(args.Save);
        session.Activate();
        if (Get(session).Items.ElementAtOrDefault(args.Item)?.Pokemon is not { } pk)
            throw new BridgeException("no_import", "This Pokémon cannot be imported.");
        var at = args.At ?? FindEmpty(session.Save, session.Box) ?? throw new BridgeException("boxes_full", "There is no empty slot in this box or the ones after it.");
        if (!SlotAccess.CanWrite(session.Save, at))
            throw new BridgeException("slot_locked", "Pokémon cannot be put here.");
        var editor = PokemonEditor.Import(session, at, pk);
        (session.Editor, session.Import) = (editor, null);
        return new PokemonChanged(SaveMethods.Describe(session), editor.Describe(null));
    }

    private static SlotRef? FindEmpty(SaveFile save, int box) => GetSlots(save, box).FirstOrDefault(at => IsFree(save, at));

    private static IEnumerable<SlotRef> GetSlots(SaveFile save, int firstBox) =>
        Enumerable.Range(firstBox, Math.Max(0, save.BoxCount - firstBox)).SelectMany(box => Enumerable.Range(0, save.BoxSlotCount).Select(slot => new SlotRef(SlotAccess.Box, box, slot)));

    private static bool IsFree(SaveFile save, SlotRef at) =>
        SlotAccess.CanWrite(save, at) && !save.IsBoxSlotOverwriteProtected(at.Group, at.Slot) && SlotAccess.Read(save, at).Species == 0;

    private static ImportStored Store(ImportStoreArgs args)
    {
        var session = Sessions.Get(args.Save);
        SlotAccess.CheckBox(session.Save, args.Box);
        session.Activate();
        var list = Get(session);
        var (count, skipped) = (0, 0);
        SlotRef? first = null;
        PKM? moved = null;
        session.History.TryEdit(args.Box, save =>
        {
            if (args.Mode == Exact)
            {
                count = Restore(save, list.Slots ?? throw new BridgeException("no_import", "This is not the content of a box."), args.Box);
                return true;
            }
            if (args.Mode == Clear)
                ClearFrom(save, args.Box);
            else if (args.Mode != Empty)
                throw new BridgeException("bad_request", $"There is no mode {args.Mode}.");
            using var slots = GetSlots(save, args.Box).Where(at => IsFree(save, at)).GetEnumerator();
            foreach (var pk in list.Items.Select(item => item.Pokemon).OfType<PKM>())
            {
                if (skipped > 0 || !slots.MoveNext())
                {
                    skipped++;
                    continue;
                }
                SlotAccess.Write(save, slots.Current, pk.Clone(), EntityImportSettings.All);
                count++;
                if (first is null)
                    (first, moved) = (slots.Current, SlotAccess.Read(save, slots.Current));
            }
            if (count == 0)
                throw new BridgeException("boxes_full", "There is no empty slot in this box or the ones after it.");
            return true;
        });
        session.Import = null;
        session.Box = first is null ? args.Box : SlotAccess.Find(session.Save, first, moved!).Group;
        return new ImportStored(SaveMethods.Describe(session), count, skipped);
    }

    /// <summary>Pokémon that the game needs stay, as with PKHeX's own tools.</summary>
    private static void ClearFrom(SaveFile save, int box)
    {
        foreach (var at in GetSlots(save, box))
        {
            if (SlotAccess.Read(save, at).Species != 0 && SlotAccess.CanWrite(save, at) && !save.IsBoxSlotOverwriteProtected(at.Group, at.Slot) && save.GetBoxSlotFlags(at.Group, at.Slot).IsParty() < 0)
                SlotAccess.Write(save, at, save.BlankPKM, EntityImportSettings.Verbatim);
        }
    }

    private static int Restore(SaveFile save, PKM[] content, int box)
    {
        var slots = GetSlots(save, content.Length == save.SlotCount ? 0 : box).Take(content.Length).ToArray();
        var settings = EntityImportSettings.All.Without(EntityImportFlags.Adapt);
        for (var i = 0; i < slots.Length; i++)
        {
            var at = slots[i];
            if (content[i].Species == 0 && SlotAccess.Read(save, at).Species == 0)
                continue;
            if (!SlotAccess.CanWrite(save, at) || save.IsBoxSlotOverwriteProtected(at.Group, at.Slot))
                throw new BridgeException("slot_locked", "Some of these slots are locked by the game, for example because the Pokémon are in a battle team.");
            SlotAccess.Write(save, at, content[i].Clone(), settings);
        }
        return content.Count(pk => pk.Species != 0);
    }

    // Team links. The app downloads the text, and only after asking.

    private static string? FindLink(string text) =>
        ShowdownTeam.IsURL(text, out var url) || PokepasteTeam.IsURL(text, out url) ? url : null;

    private static string ReadReply(string reply)
    {
        // Showdown wraps the text in JSON, PokéPaste does not.
        var text = reply;
        return ShowdownTeam.GetFromReply(ref text) ? text : reply;
    }
}

internal sealed record TeamText(string Text);
