using PKHeX.Core;

namespace PkhexBridge;

/// <summary>
/// An editor for one part of a save. It works on its own copy of the save, which replaces the open one when the user
/// is done. The rules follow the editor of the same name in PKHeX.WinForms.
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

    /// <summary>Writes what the editor keeps outside the save. Can be called more than once.</summary>
    public virtual void Finish()
    {
    }

    /// <summary>The number in a page such as "mail:3", which must be below <paramref name="count"/>.</summary>
    protected static int GetNumber(string page, int count) =>
        int.TryParse(page.AsSpan(page.IndexOf(':') + 1), out var number) && (uint)number < (uint)count ? number : throw NoPage();

    protected static BridgeException NoPage() => new("invalid_page", "This editor does not have that page.");

    protected static BridgeException Invalid(string message) => new("invalid_value", message);
}

/// <summary>The save editor the user has open.</summary>
/// <param name="copy">The save that <paramref name="form"/> changes.</param>
internal sealed class OpenForm(Session session, SaveEditor editor, SaveFile copy, SaveForm form)
{
    private readonly int _version = session.History.Version;

    public bool Dirty { get; private set; }

    public FormState Describe(string? page, FormView view, string? message = null)
    {
        var pages = form.Pages;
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
        return new FormState(editor.Id, editor.Title, Dirty, pages, builder.Build(page), message);
    }

    private FormBuilder Create(string page, FormView view)
    {
        var builder = new FormBuilder(session.Lists.Get, view);
        form.Add(builder, page);
        return builder;
    }

    public FormState Change(string page, FormView view, Action<FormBuilder> change)
    {
        var builder = Create(page, view);
        change(builder);
        Dirty |= !builder.OnlyView;
        return Describe(page, view, builder.Message);
    }

    public FormFile Export(string page, FormView view, string action) => Create(page, view).Export(action);

    /// <summary>Makes the edited copy the open save, as one step to undo.</summary>
    public void Commit()
    {
        if (!Dirty)
            return;
        if (session.History.Version != _version)
            throw new BridgeException("save_changed", "The save has changed since this editor was opened. Close the editor and open it again.");
        form.Finish();
        session.History.Replace(copy);
    }

    /// <summary>The save as it would be if the user were done now, or null if that is not possible yet.</summary>
    public SaveFile? TryFinish()
    {
        try
        {
            form.Finish();
            return copy;
        }
        catch (BridgeException)
        {
            return null; // the rest of the save still needs its recovery copy
        }
    }
}
