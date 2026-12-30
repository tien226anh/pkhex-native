using PKHeX.Core;

namespace PkhexBridge;

/// <summary>Characters the games have on their own keyboards.</summary>
internal static class SpecialText
{
    private static readonly string[] Symbols = ["…", "♂", "♀", "♠", "♣", "♥", "♦", "★", "◎", "○", "□", "△", "◇", "♪", "☀", "☁", "☂", "☃"];
    private static readonly string[] Faces = ["Neutral", "Happy", "Sad", "Angry", "Arrow up", "Arrow down", "Zz"];

    // Generation 5 and the 3DS games have the same characters in the same order, but at other code points.
    private static readonly IReadOnlyList<FormOption> Gen5 = Create(0x2460, 0x246C);
    private static readonly IReadOnlyList<FormOption> Gen67 = Create(0xE081, 0xE08D);
    private static readonly IReadOnlyList<FormOption> Switch = [.. Symbols.Select(symbol => new FormOption(symbol[0], symbol))];

    public static IReadOnlyList<FormOption>? GetCharacters(EntityContext context) => context switch
    {
        EntityContext.Gen5 => Gen5,
        EntityContext.Gen6 or EntityContext.Gen7 or EntityContext.Gen7b => Gen67,
        _ when !context.IsEraPreSwitch => Switch,
        _ => null,
    };

    private static IReadOnlyList<FormOption> Create(int first, int symbols) =>
    [
        .. Faces.Append("×").Append("÷").Select((name, i) => new FormOption(first + i, name)),
        .. Symbols.Concat(Faces.Select(face => $"{face} (narrow)")).Select((name, i) => new FormOption(symbols + i, name)),
    ];
}
