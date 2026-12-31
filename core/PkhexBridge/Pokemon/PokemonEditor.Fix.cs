using PKHeX.Core;

namespace PkhexBridge;

internal sealed partial class PokemonEditor
{
    private static readonly TimeSpan FixLimit = TimeSpan.FromSeconds(5);

    /// <summary>What the user was shown last. Some values are random, so looking for it again would find another one.</summary>
    /// <param name="Before">The Pokémon that it is for.</param>
    /// <param name="After">What to store.</param>
    /// <param name="Stored">What will be in the slot then, which can differ, because the game adapts some values.</param>
    private sealed record Fix(PKM Before, PKM After, PKM Stored);

    private Fix? _fix;

    /// <summary>Looks for what makes the Pokémon legal, without changing it.</summary>
    public PokemonFix FindFix()
    {
        _fix = null;
        if (_pk.Species == 0)
            throw new BridgeException("no_species", "Choose a species first.");
        if (Legality.Valid)
            return new PokemonFix([]);
        TryStore(_pk); // fails at once if the game has locked the slot
        var legalizer = new Legalizer(Save, SlotAccess.GetStorageType(Save, _at), FixLimit);
        if (legalizer.Find(_pk) is not { } after)
            return new PokemonFix([], legalizer.Problem);

        var stored = TryStore(after);
        var legality = new LegalityAnalysis(stored, Save.Personal, SlotAccess.GetStorageType(Save, _at));
        if (!legality.Valid)
            return new PokemonFix([], Legalizer.GetProblem(legality));
        _fix = new Fix(_pk.Clone(), after, stored);
        return new PokemonFix(Changes.Find(_pk, stored, Lists));
    }

    /// <summary>Stores what <see cref="FindFix"/> has shown, as one step to undo.</summary>
    public void ApplyFix()
    {
        if (_fix is not { } fix || !IsSame(fix.Before, _pk))
            throw new BridgeException("pokemon_changed", "The Pokémon has changed since then. Try again.");
        var now = Remember();
        try
        {
            _pk = fix.After.Clone();
            _own = null;
            Forget();
            _trainerChanged = _handlerChanged = true; // both are settled already
            Store(null, changed: true);
            _trainerChanged = _handlerChanged = false;
            _fix = null;
        }
        catch
        {
            Restore(now);
            throw;
        }
    }

    /// <summary>What would be in the slot after storing a Pokémon there.</summary>
    private PKM TryStore(PKM pk)
    {
        var (trainerChanged, handlerChanged) = (_trainerChanged, _handlerChanged);
        _trainerChanged = _handlerChanged = true;
        try
        {
            var save = History.Copy(Save);
            var at = WriteTo(save, pk, SlotAccess.Read(save, _at));
            var stored = SlotAccess.Read(save, at).Clone();
            if (!stored.PartyStatsPresent)
                UpdateStats(stored, save);
            return stored;
        }
        finally
        {
            (_trainerChanged, _handlerChanged) = (trainerChanged, handlerChanged);
        }
    }
}
