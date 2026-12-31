using System.Text.Json;
using PKHeX.Core;

namespace PkhexBridge;

/// <param name="Page">The page to return besides the card, if any.</param>
internal sealed record PokemonLoadArgs(int Save, SlotRef At, string? Page = null);
internal sealed record PokemonArgs(int Save, string? Page = null);
/// <param name="Page">The page with the field: "card" or another one.</param>
/// <param name="Open">The page to return besides the card.</param>
/// <param name="Preview">Only show what would change.</param>
internal sealed record PokemonSetArgs(int Save, string Page, string Field, JsonElement Value, string? Open = null, bool Preview = false);
internal sealed record PokemonActionArgs(int Save, string Page, string Action, string? Open = null);

/// <summary>The Pokémon in the editor. It is the one in the save, except in an empty slot.</summary>
/// <param name="Place">What to call the slot.</param>
/// <param name="IsNew">The slot is empty. Choosing a species puts a new Pokémon there.</param>
/// <param name="Problems">How many problems make it illegal.</param>
/// <param name="Sprite">See <see cref="SpriteName"/>.</param>
/// <param name="Gender">"Male", "Female" or null.</param>
/// <param name="Issue">The first problem.</param>
/// <param name="Pages">All pages but the card.</param>
/// <param name="Page">The one that is open.</param>
internal sealed record PokemonState(
    SlotRef At, string Place, bool IsNew, int SpeciesId, string Species, string Nickname, int Level, bool Shiny, bool Egg,
    bool Legal, int Problems, string Sprite, IReadOnlyList<TypeInfo> Types, string? Gender, PokemonIssue? Issue, IReadOnlyList<PageInfo> Pages, FormPage Card, FormPage? Page);

internal sealed record PokemonIssue(string Text);

internal sealed record PokemonFixArgs(int Save, string? Open = null);

/// <summary>What would make the Pokémon legal.</summary>
/// <param name="Changes">What matters most comes first. Empty if nothing was found.</param>
/// <param name="Problem">The problem that is left if nothing was found.</param>
internal sealed record PokemonFix(IReadOnlyList<PokemonChange> Changes, string? Problem = null);

/// <param name="Important">Something is lost that the user may care about.</param>
internal sealed record PokemonChange(string Label, string Before, string After, bool Important = false);

/// <param name="Parent">The page that leads to this one, for pages that are not tabs.</param>
/// <param name="Summary">What is on the page, in one line.</param>
internal sealed record PageInfo(string Id, string Title, string? Parent = null, string? Summary = null);

/// <summary>The save and the Pokémon after a change.</summary>
internal sealed record PokemonChanged(SaveInfo Save, PokemonState Pokemon);

internal sealed record PokemonImportArgs(int Save, string Text, string? Open = null);

/// <param name="Notes">What could not be used.</param>
internal sealed record PokemonImported(SaveInfo Save, PokemonState Pokemon, IReadOnlyList<string> Notes);

internal sealed record LegalMoves(IReadOnlyList<int> Moves);

internal static class PokemonMethods
{
    public static void Register(MethodTable methods)
    {
        var json = BridgeJson.Default;
        methods.Add("pokemon.load", json.PokemonLoadArgs, json.ResultPokemonState, (args, _) => Load(args));
        methods.Add("pokemon.page", json.PokemonArgs, json.ResultPokemonState, (args, _) => Editor(args.Save).Describe(args.Page));
        methods.Add("pokemon.set", json.PokemonSetArgs, json.ResultPokemonChanged, (args, _) => Set(args));
        methods.Add("pokemon.action", json.PokemonActionArgs, json.ResultPokemonChanged, (args, _) =>
        {
            var editor = Editor(args.Save);
            editor.Run(args.Page, args.Action);
            return Changed(args.Save, editor.Describe(args.Open));
        });
        methods.Add("pokemon.fix", json.PokemonFixArgs, json.ResultPokemonFix, (args, _) => Editor(args.Save).FindFix());
        methods.Add("pokemon.fix.apply", json.PokemonFixArgs, json.ResultPokemonChanged, (args, _) =>
        {
            var editor = Editor(args.Save);
            editor.ApplyFix();
            return Changed(args.Save, editor.Describe(args.Open));
        });
        methods.Add("pokemon.legalMoves", json.PokemonArgs, json.ResultLegalMoves, (args, _) => new LegalMoves(Editor(args.Save).GetLegalMoves()));
        methods.Add("pokemon.import", json.PokemonImportArgs, json.ResultPokemonImported, (args, _) => Editor(args.Save).Import(args.Open, args.Text));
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

    private static PokemonChanged Set(PokemonSetArgs args)
    {
        var editor = Editor(args.Save);
        void Put(FormBuilder form) => form.Set(args.Field, args.Value);
        if (args.Preview)
            return Changed(args.Save, editor.Preview(args.Page, Put, args.Open));
        editor.Change(args.Page, Put, args.Field);
        var state = editor.Describe(args.Open);
        var page = args.Page == PokemonEditor.Card ? state.Card : args.Page == args.Open ? state.Page : null;
        if (page?.Shows(args.Field, args.Value) != true)
            Sessions.Get(args.Save).History.EndStep();
        return Changed(args.Save, state);
    }

    private static PokemonChanged Changed(int save, PokemonState pokemon) => new(SaveMethods.Describe(Sessions.Get(save)), pokemon);
}
