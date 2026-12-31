using System.Text.Json;
using PKHeX.Core;

namespace PkhexBridge;

/// <summary>
/// An editor for one part of a save. It works on its own copy of the save, which replaces the open one after every
/// change. The rules follow the editor of the same name in PKHeX.WinForms.
/// </summary>
internal abstract class SaveForm
{
    public const string Main = "main";

    /// <summary>The pages to show as tabs. The first one is shown first.</summary>
    public virtual IReadOnlyList<PageInfo> Pages { get; } = [new(Main, "Main")];

    /// <summary>Adds the fields of a page. A setter must either succeed or change nothing.</summary>
    /// <param name="page">
    /// One of <see cref="Pages"/>, or a page that one of them links to. Those have a name and an argument, as in "mail:3".
    /// </param>
    public abstract void Add(FormBuilder form, string page);

    /// <summary>Writes what the editor keeps outside the save. Called after every change.</summary>
    public virtual void Finish()
    {
    }

    /// <summary>
    /// Takes over what the user chose to see. Called when this editor replaces one of the same kind, because the save
    /// changed in another way.
    /// </summary>
    public virtual void Continue(SaveForm earlier)
    {
    }

    /// <summary>The number in a page such as "mail:3", which must be below <paramref name="count"/>.</summary>
    protected static int GetNumber(string page, int count) =>
        int.TryParse(page.AsSpan(page.IndexOf(':') + 1), out var number) && (uint)number < (uint)count ? number : throw NoPage();

    protected static BridgeException NoPage() => new("invalid_page", "This editor does not have that page.");

    protected static BridgeException Invalid(string message) => new("invalid_value", message);
}

/// <summary>The save editor the user has open. Every change is stored in the save at once.</summary>
internal sealed class OpenForm
{
    private static int _forms;

    private readonly Session _session;
    private readonly SaveEditor _editor;
    private readonly int _id = ++_forms;

    /// <summary>The save that <see cref="_form"/> changes.</summary>
    private SaveFile _copy;
    private SaveForm _form;

    /// <summary>The state of the save that <see cref="_copy"/> is equal to.</summary>
    private int _version;

    public OpenForm(Session session, SaveEditor editor)
    {
        (_session, _editor) = (session, editor);
        (_copy, _form, _version) = Create();
    }

    private (SaveFile, SaveForm, int) Create()
    {
        var copy = History.Copy(_session.Save);
        return (copy, _editor.Create!(copy, _session.Opened), _session.History.Version);
    }

    /// <summary>Starts again if the save changed in another way, for example because the user went back a step.</summary>
    private void Refresh()
    {
        if (_session.History.Version != _version)
            Restart();
    }

    private void Restart()
    {
        var earlier = _form;
        (_copy, _form, _version) = Create();
        _form.Continue(earlier);
    }

    public FormState Describe(string? page, FormView view, string? message = null)
    {
        Refresh();
        var pages = _form.Pages;
        page ??= pages[0].Id;
        FormBuilder builder;
        try
        {
            builder = Create(page, view);
        }
        catch (BridgeException e) when (e.Code == "invalid_page" && page != pages[0].Id)
        {
            // A change can take away the page that is shown.
            page = pages[0].Id;
            builder = Create(page, view);
        }
        return new FormState(_editor.Id, _editor.Title, pages, builder.Build(page), message);
    }

    private FormBuilder Create(string page, FormView view)
    {
        var builder = new FormBuilder(_session.Lists.Get, view);
        _form.Add(builder, page);
        return builder;
    }

    /// <summary>Changes a field and stores that. Changing it again directly afterwards is not another step to undo.</summary>
    public FormState Set(string page, FormView view, string field, JsonElement value)
    {
        var state = Change(page, view, form => form.Set(field, value), field);
        if (!state.Page.Shows(field, value))
            _session.History.EndStep();
        return state;
    }

    /// <summary>Does something that is always a step of its own, and stores it.</summary>
    public FormState Run(string page, FormView view, Action<FormBuilder> run) => Change(page, view, run, null);

    private FormState Change(string page, FormView view, Action<FormBuilder> change, string? field)
    {
        Refresh();
        var builder = Create(page, view);
        change(builder);
        if (builder.OnlyView)
        {
            _session.History.EndStep(); // the same field can now be about something else
        }
        else
        {
            try
            {
                _form.Finish();
                _session.History.Replace(_copy, field is null ? null : $"form {_id} {page} {field}");
                _version = _session.History.Version;
            }
            catch
            {
                Restart(); // drops what could not be stored
                throw;
            }
        }
        return Describe(page, view, builder.Message);
    }

    public FormFile Export(string page, FormView view, string action)
    {
        Refresh();
        return Create(page, view).Export(action);
    }
}
