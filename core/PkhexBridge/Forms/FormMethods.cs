using System.Text.Json;

namespace PkhexBridge;

/// <param name="Later">What PKHeX also offers for this save, but this app does not yet.</param>
internal sealed record SaveEditorList(IReadOnlyList<SaveEditorInfo> Editors, IReadOnlyList<string> Later);

internal sealed record SaveEditorInfo(string Id, string Title);

internal sealed record FormOpenArgs(int Save, string Editor);

/// <param name="Page">The page to return, the first one by default.</param>
/// <param name="Search">Only return entries with this text, on pages that have a search.</param>
/// <param name="Limit">How many entries to return at most.</param>
internal sealed record FormArgs(int Save, string? Page = null, string Search = "", int Limit = FormView.DefaultLimit);

internal sealed record FormSetArgs(int Save, string Page, string Field, JsonElement Value, string Search = "", int Limit = FormView.DefaultLimit);

/// <param name="Name">The name of the file, for actions that need one. Its content is the binary input.</param>
/// <param name="Width">For a picture, whose binary input is one byte of brightness for each pixel.</param>
internal sealed record FormActionArgs(
    int Save, string Page, string Action, string? Name = null, int? Width = null, int? Height = null, string Search = "", int Limit = FormView.DefaultLimit);

/// <param name="Dirty">Whether there are changes that are not in the save.</param>
/// <param name="Message">What the user should know about the last change.</param>
internal sealed record FormState(string Editor, string Title, bool Dirty, IReadOnlyList<PageInfo> Pages, FormPage Page, string? Message = null);

/// <summary>The save editors. One can be open at a time.</summary>
internal static class FormMethods
{
    public static void Register(MethodTable methods)
    {
        var json = BridgeJson.Default;
        methods.Add("save.editors", json.SaveArgs, json.ResultSaveEditorList, (args, _) => List(args));
        methods.Add("form.open", json.FormOpenArgs, json.ResultFormState, (args, _) => Open(args));
        methods.Add("form.page", json.FormArgs, json.ResultFormState, (args, _) =>
            Get(args.Save).Describe(args.Page, new FormView(args.Search, args.Limit)));
        methods.Add("form.set", json.FormSetArgs, json.ResultFormState, (args, _) =>
            Get(args.Save).Change(args.Page, new FormView(args.Search, args.Limit), form => form.Set(args.Field, args.Value)));
        methods.Add("form.action", json.FormActionArgs, json.ResultFormState, (args, _) =>
            Get(args.Save).Change(args.Page, new FormView(args.Search, args.Limit), form => form.Run(args.Action)));
        methods.Add("form.import", json.FormActionArgs, json.ResultFormState, (args, data) =>
            Get(args.Save).Change(args.Page, new FormView(args.Search, args.Limit), form => Import(form, args, data)));
        methods.Add("form.export", json.FormActionArgs, json.ResultExportedFile, (args, _) =>
        {
            var file = Get(args.Save).Export(args.Page, new FormView(args.Search, args.Limit), args.Action);
            var blob = Blobs.Add(file.Data);
            return new ExportedFile(blob.Blob, blob.Length, PKHeX.Core.PathUtil.CleanFileName(file.Name));
        });
        methods.Add("form.commit", json.SaveArgs, json.ResultSaveInfo, (args, _) =>
        {
            Get(args.Save).Commit();
            var session = Sessions.Get(args.Save);
            session.Form = null;
            return SaveMethods.Describe(session);
        });
        methods.Add("form.cancel", json.SaveArgs, json.ResultNothing, (args, _) =>
        {
            Sessions.Get(args.Save).Form = null;
            return new Nothing();
        });
    }

    private static void Import(FormBuilder form, FormActionArgs args, byte[] data)
    {
        if (args is { Width: { } width, Height: { } height })
        {
            if (width <= 0 || height <= 0 || (long)width * height != data.Length)
                throw new BridgeException("bad_request", "The size of the picture is wrong.");
            form.ImportPicture(args.Action, data, width, height);
        }
        else
        {
            form.Import(args.Action, args.Name ?? "", data);
        }
    }

    private static SaveEditorList List(SaveArgs args)
    {
        var save = Sessions.Get(args.Save).Save;
        var offered = SaveEditors.GetOffered(save);
        return new SaveEditorList(
            [.. offered.Where(editor => editor.IsReady(save)).Select(editor => new SaveEditorInfo(editor.Id, editor.Title))],
            [.. offered.Where(editor => !editor.IsReady(save) && !editor.IsElsewhere).Select(editor => editor.Title)]);
    }

    private static OpenForm Get(int save)
    {
        var session = Sessions.Get(save);
        session.Activate();
        return session.Form ?? throw new BridgeException("no_editor", "No save editor is open.");
    }

    private static FormState Open(FormOpenArgs args)
    {
        var session = Sessions.Get(args.Save);
        session.Activate();
        var editor = SaveEditors.GetOffered(session.Save).FirstOrDefault(editor => editor.Id == args.Editor && editor.IsReady(session.Save))
            ?? throw new BridgeException("unknown_editor", "This save does not have that editor.");
        var copy = History.Copy(session.Save);
        var form = new OpenForm(session, editor, copy, editor.Create!(copy, session.Opened));
        var state = form.Describe(null, new FormView());
        session.Form = form;
        return state;
    }
}
