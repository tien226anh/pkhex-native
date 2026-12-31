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

    /// <summary>What the last step changed, while another change of the same thing may still replace it.</summary>
    private string? _step;

    public SaveFile Save { get; private set; } = save;

    /// <summary>Identifies the current state. Going back to a state brings its version back too.</summary>
    public int Version { get; private set; }

    public bool Dirty => Version != _savedVersion;
    public bool CanUndo => _undo.Count > 0;
    public bool CanRedo => _redo.Count > 0;

    public void Edit(int? box, Action<SaveFile> edit) => TryEdit(box, save =>
    {
        edit(save);
        return true;
    });

    /// <param name="edit">Returns whether it changed anything. If not, there is nothing to undo.</param>
    /// <param name="step">
    /// Names what is changed. If that is also what the last step changed, this one takes its place and starts from the
    /// state before it, so that trying several values is one step. A replaced step that changes nothing any more goes.
    /// </param>
    public bool TryEdit(int? box, Func<SaveFile, bool> edit, string? step = null)
    {
        var replaces = Replaces(step);
        var copy = Copy(replaces ? _undo[^1].Save : Save);
        if (edit(copy))
        {
            Add(copy, box, replaces, step);
            return true;
        }
        if (replaces)
        {
            (Save, Version) = (_undo[^1].Save, _undo[^1].Version);
            _undo.RemoveAt(_undo.Count - 1);
            _step = null;
        }
        return false;
    }

    /// <summary>Makes a copy that was edited elsewhere the current state.</summary>
    /// <param name="step">As for <see cref="TryEdit"/>, but the copy has all earlier changes already.</param>
    public void Replace(SaveFile edited, string? step = null) => Add(edited, null, Replaces(step), step);

    /// <summary>Whether an edit of this kind would take the place of the last one.</summary>
    public bool Replaces(string? step) => step is not null && step == _step && _undo.Count > 0;

    /// <summary>Makes the next edit a step of its own, even if it changes the same thing.</summary>
    public void EndStep() => _step = null;

    private void Add(SaveFile edited, int? box, bool replaces, string? step)
    {
        var settled = Settle(edited);
        if (!replaces)
            _undo.Add(new State(Save, Version, box));
        if (_undo.Count > _limit)
            _undo.RemoveAt(0);
        _redo.Clear();
        Save = settled;
        Version = ++_lastVersion;
        _step = step;
    }

    /// <summary>
    /// Some games store boxes without gaps, so Pokémon move forward when the save is written. That has to happen now:
    /// otherwise the app would show slots that the next edit no longer finds.
    /// </summary>
    private static SaveFile Settle(SaveFile save)
    {
        if (save is IStorageCleanup storage)
            storage.FixStoragePreWrite();
        if (save is SAV1 { BoxesInitialized: false } rby)
            Settle(rby);
        return Copy(save);
    }

    /// <summary>
    /// Until the player changes boxes for the first time, this game only uses the current one. PKHeX 26.12.2 makes
    /// two mistakes then: it only sees Pokémon in the first slot of other boxes and drops the rest, and it does not
    /// write the current box when that is empty, so the last Pokémon comes back.
    /// </summary>
    private static void Settle(SAV1 save)
    {
        if (Enumerable.Range(0, save.BoxCount).Any(box => box != save.CurrentBox && !IsEmpty(box)))
            save.BoxesInitialized = true;
        if (!IsEmpty(save.CurrentBox))
            return;
        var list = save.Data[(save.Japanese ? SAV1Offsets.JPN : SAV1Offsets.INT).CurrentBox..];
        (list[0], list[1]) = (0, 0xFF); // no Pokémon

        bool IsEmpty(int box) => save.GetBoxData(box).All(pk => pk.Species == 0);
    }

    /// <summary>Returns the box that changed, if there was something to undo and it was in a box.</summary>
    public int? Undo() => Move(_undo, _redo);

    /// <inheritdoc cref="Undo"/>
    public int? Redo() => Move(_redo, _undo);

    public void MarkSaved(int version) => (_savedVersion, _step) = (version, null);

    private int? Move(List<State> from, List<State> to)
    {
        _step = null;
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
