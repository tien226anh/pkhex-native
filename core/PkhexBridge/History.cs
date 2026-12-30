using PKHeX.Core;

namespace PkhexBridge;

/// <summary>
/// The current state of a save and the states before and after it. Every edit works on a copy that replaces the
/// current state only when it succeeds, so undoing is exact and a failed edit changes nothing. PKHeX's own slot
/// history is not used because it leaves side effects such as Pokédex entries behind.
/// </summary>
internal sealed class History(SaveFile save, int size, bool unsaved = false)
{
    /// <summary>How much memory earlier states may use, about 20 steps for the largest saves.</summary>
    private const int Budget = 96 * 1024 * 1024;

    /// <param name="Box">The box to show after moving to this state, if the edit was in a box.</param>
    private readonly record struct State(SaveFile Save, int Version, int? Box);

    private readonly int _limit = Math.Clamp(Budget / Math.Max(size, 1), 5, 100);
    private readonly List<State> _undo = [];
    private readonly List<State> _redo = [];
    private int _lastVersion;
    private int _savedVersion = unsaved ? -1 : 0;

    public SaveFile Save { get; private set; } = save;

    /// <summary>Identifies the current state. Going back to a state brings its version back too.</summary>
    public int Version { get; private set; }

    public bool Dirty => Version != _savedVersion;
    public bool CanUndo => _undo.Count > 0;
    public bool CanRedo => _redo.Count > 0;

    public void Edit(int? box, Action<SaveFile> edit)
    {
        var copy = Copy(Save);
        edit(copy);
        _undo.Add(new State(Save, Version, box));
        if (_undo.Count > _limit)
            _undo.RemoveAt(0);
        _redo.Clear();
        Save = copy;
        Version = ++_lastVersion;
    }

    /// <summary>Returns the box that changed, if there was something to undo and it was in a box.</summary>
    public int? Undo() => Move(_undo, _redo);

    /// <inheritdoc cref="Undo"/>
    public int? Redo() => Move(_redo, _undo);

    public void MarkSaved(int version) => _savedVersion = version;

    private int? Move(List<State> from, List<State> to)
    {
        if (from.Count == 0)
            return null;
        var state = from[^1];
        from.RemoveAt(from.Count - 1);
        to.Add(new State(Save, Version, state.Box));
        (Save, Version) = (state.Save, state.Version);
        return state.Box;
    }

    /// <summary>Copies a save including what PKHeX's Clone leaves out.</summary>
    internal static SaveFile Copy(SaveFile save)
    {
        // Some games keep parts apart until they are written: boxes in Stadium, the Strategy Memo in Colosseum.
        save.Write();
        var copy = save.Clone();
        // Generation 3 saves do not store which game of a pair they are from.
        if (save is SAV3FRLG)
            ((SAV3FRLG)copy).ResetPersonal(save.Version);
        else if (save is SAV3)
            copy.Version = save.Version;
        return copy;
    }
}
