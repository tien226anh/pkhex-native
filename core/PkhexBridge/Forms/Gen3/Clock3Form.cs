using PKHeX.Core;

namespace PkhexBridge;

/// <summary>The clock of Ruby, Sapphire and Emerald, from SAV_RTC3.cs.</summary>
internal sealed class Clock3Form(ISaveBlock3SmallHoenn small) : SaveForm
{
    /// <summary>The day from which berries grow again in games with the berry glitch.</summary>
    private const int DayAfterGlitch = (2 * 366) + 2;

    public override void Add(FormBuilder form, string page)
    {
        if (page != Main)
            throw NoPage();
        AddTime(form, "Initial time", "initial", () => small.ClockInitial, clock => small.ClockInitial = clock);
        AddTime(form, "Time elapsed", "elapsed", () => small.ClockElapsed, clock => small.ClockElapsed = clock);
        var tools = form.Section("Tools").Actions;
        tools.Add(form.Action("reset", "Reset the clock", () =>
        {
            small.ClockInitial = new RTC3(new byte[RTC3.Size]);
            small.ClockElapsed = new RTC3(new byte[RTC3.Size]);
        }));
        tools.Add(form.Action("berryFix", "Fix the berry glitch", () =>
        {
            var clock = small.ClockElapsed;
            if ((short)clock.Day < DayAfterGlitch) // the game can count days below zero
                clock.Day = DayAfterGlitch;
            small.ClockElapsed = clock;
            form.Message = $"The clock is at day {clock.Day}.";
        }));
    }

    private static void AddTime(FormBuilder form, string title, string id, Func<RTC3> get, Action<RTC3> set)
    {
        var clock = get();
        form.Section(title,
            form.Int($"{id}Days", "Days", clock.Day, 0, ushort.MaxValue, value => Set(changed => changed.Day = (int)value)),
            form.Int($"{id}Hours", "Hours", clock.Hour, 0, 23, value => Set(changed => changed.Hour = (int)value)),
            form.Int($"{id}Minutes", "Minutes", clock.Minute, 0, 59, value => Set(changed => changed.Minute = (int)value)),
            form.Int($"{id}Seconds", "Seconds", clock.Second, 0, 59, value => Set(changed => changed.Second = (int)value)));

        void Set(Action<RTC3> change)
        {
            var changed = get();
            change(changed);
            set(changed);
        }
    }
}
