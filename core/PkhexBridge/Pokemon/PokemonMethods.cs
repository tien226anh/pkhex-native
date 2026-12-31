using System.Text.Json;
using PKHeX.Core;

namespace PkhexBridge;

/// <summary><paramref name="Page"/> is the page to return, "main" by default.</summary>
internal sealed record PokemonLoadArgs(int Save, SlotRef At, string? Page = null);
internal sealed record PokemonArgs(int Save, string? Page = null);
internal sealed record PokemonSetArgs(int Save, string Page, string Field, JsonElement Value);
internal sealed record PokemonActionArgs(int Save, string Page, string Action);

/// <summary>The Pokémon in the editor. It is only in the save after pokemon.store.</summary>
/// <param name="Place">What to call the slot.</param>
/// <param name="IsNew">The slot is empty, so this is a new Pokémon.</param>
/// <param name="Dirty">Whether there are changes that are not in the save.</param>
/// <param name="Problems">How many problems make it illegal.</param>
/// <param name="Sprite">See <see cref="SpriteName"/>.</param>
/// <param name="Gender">"Male", "Female" or null.</param>
internal sealed record PokemonState(
    SlotRef At, string Place, bool IsNew, bool Dirty, int SpeciesId, string Species, string Nickname, int Level, bool Shiny, bool Egg,
    bool Legal, int Problems, string Sprite, IReadOnlyList<TypeInfo> Types, string? Gender, IReadOnlyList<PageInfo> Pages, FormPage Page);

/// <param name="Parent">The page that leads to this one, for pages that are not tabs.</param>
internal sealed record PageInfo(string Id, string Title, string? Parent = null);

internal sealed record PokemonStored(SaveInfo Save, PokemonState Pokemon);

internal sealed record PokemonImportArgs(int Save, string Page, string Text);

/// <param name="Notes">What could not be used.</param>
internal sealed record PokemonImported(PokemonState Pokemon, IReadOnlyList<string> Notes);

internal sealed record LegalMoves(IReadOnlyList<int> Moves);

internal static class PokemonMethods
{
    public static void Register(MethodTable methods)
    {
        var json = BridgeJson.Default;
        methods.Add("pokemon.load", json.PokemonLoadArgs, json.ResultPokemonState, (args, _) => Load(args));
        methods.Add("pokemon.page", json.PokemonArgs, json.ResultPokemonState, (args, _) => Editor(args.Save).Describe(args.Page));
        methods.Add("pokemon.set", json.PokemonSetArgs, json.ResultPokemonState, (args, _) =>
            Editor(args.Save).Change(args.Page, form => form.Set(args.Field, args.Value)));
        methods.Add("pokemon.action", json.PokemonActionArgs, json.ResultPokemonState, (args, _) =>
            Editor(args.Save).Change(args.Page, form => form.Run(args.Action)));
        methods.Add("pokemon.legalMoves", json.PokemonArgs, json.ResultLegalMoves, (args, _) => new LegalMoves(Editor(args.Save).GetLegalMoves()));
        methods.Add("pokemon.store", json.PokemonArgs, json.ResultPokemonStored, (args, _) => Store(args));
        methods.Add("pokemon.import", json.PokemonImportArgs, json.ResultPokemonImported, (args, _) => Editor(args.Save).Import(args.Page, args.Text));
        methods.Add("pokemon.close", json.PokemonArgs, json.ResultNothing, (args, _) =>
        {
            Sessions.Get(args.Save).Editor = null;
            return new Nothing();
        });
    }

    private static PokemonEditor Editor(int save)
    {
        var session = Sessions.Get(save);
        session.Activate();
        return session.Editor ?? throw new BridgeException("no_pokemon", "No Pokémon is open.");
    }

    private static PokemonState Load(PokemonLoadArgs args)
    {
        var session = Sessions.Get(args.Save);
        if (!SlotAccess.CanWrite(session.Save, args.At) && args.At.Area != SlotAccess.Box)
            throw new BridgeException("slot_locked", "Pokémon cannot be edited here. Copy it to a box first.");
        session.Activate();
        var editor = new PokemonEditor(session, args.At);
        var state = editor.Describe(args.Page);
        session.Editor = editor;
        return state;
    }

    private static PokemonStored Store(PokemonArgs args)
    {
        var editor = Editor(args.Save);
        var session = Sessions.Get(args.Save);
        editor.Store();
        return new PokemonStored(SaveMethods.Describe(session), editor.Describe(args.Page));
    }
}
