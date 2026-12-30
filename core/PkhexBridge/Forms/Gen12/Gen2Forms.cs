using PKHeX.Core;

namespace PkhexBridge;

/// <summary>The clock of generation 2, from SAVEditor.cs.</summary>
internal sealed class Clock2Form(SAV2 save) : SaveForm
{
    public override void Add(FormBuilder form, string page)
    {
        if (page != Main)
            throw NoPage();
        var section = form.Section("Clock", FormBuilder.Info("about", "What it does", "The game asks for the day and time when you continue."));
        if (!save.Japanese)
            section.Fields.Add(FormBuilder.Info("password", "Password to do this in the game", $"{save.ResetKey:00000}"));
        section.Actions.Add(form.Action("reset", "Reset the clock", () =>
        {
            save.ResetRTC();
            form.Message = "The game will ask for the time.";
        }));
    }
}

/// <summary>From SAV_Misc2.cs.</summary>
internal sealed class CrystalForm(SAV2 save) : SaveForm
{
    public override void Add(FormBuilder form, string page)
    {
        if (page != Main)
            throw NoPage();
        var enabled = save.IsEnabledGSBallMobileEvent;
        var section = form.Section("GS Ball", FormBuilder.Info("about", "Celebi event",
            enabled ? "Active" : "Not active"));
        const string label = "Start the event";
        section.Actions.Add(enabled ? FormBuilder.NoAction("gsBall", label) : form.Action("gsBall", label, save.EnableGSBallMobileEvent));
    }
}
