using PKHeX.Core;

namespace PkhexBridge;

/// <summary>Battle videos of Platinum, HeartGold and SoulSilver, from SAV_DLC4.cs.</summary>
internal sealed class BattleVideo4Form(SAV4 save) : SaveForm
{
    private const int Count = 4;

    public override IReadOnlyList<PageInfo> Pages { get; } =
        [.. Enumerable.Range(0, Count).Select(i => new PageInfo(i == 0 ? Main : $"video:{i}", $"Video {i + 1}"))];

    public override void Add(FormBuilder form, string page)
    {
        var index = page == Main ? 0 : page.StartsWith("video:") ? GetNumber(page, Count) : throw NoPage();
        var video = save.GetBattleVideo(index);
        if (video is null)
        {
            form.Lines("", ["The game has not made a place for this video yet. Record one in the game first."]);
            return;
        }

        video = Copy(video); // reading the teams decrypts for a moment
        var names = video.GetTrainerNames();
        var teams = video.GetTeams();
        var isEmpty = teams.All(team => team.Length == 0);
        form.Lines("", isEmpty
            ? ["This place is empty."]
            : [$"{teams.Sum(team => team.Length)} Pokémon", $"The checksum is {(video.ChecksumValid ? "valid" : "invalid")}."]);
        for (var i = 0; i < teams.Length; i++)
        {
            if (teams[i].Length > 0)
                form.Lines($"Player {i + 1}: {(string.IsNullOrWhiteSpace(names[i]) ? "unknown" : names[i])}", [.. teams[i].Select(PokemonText.Describe)]);
        }

        var actions = form.Section().Actions;
        actions.Add(form.ImportAction("import", "Import", (_, data) =>
        {
            Import(index, data);
            form.Message = $"Video {index + 1} was replaced.";
        }));
        if (isEmpty)
            return;
        actions.Add(form.ExportAction("export", "Export", () => Export(index, false)));
        actions.Add(form.ExportAction("exportDecrypted", "Export decrypted", () => Export(index, true)));
    }

    private static BattleVideo4 Copy(BattleVideo4 video) => new(video.Data.ToArray());

    private FormFile Export(int index, bool isDecrypted)
    {
        var video = Copy(save.GetBattleVideo(index)!);
        video.SetDecryptedState(isDecrypted);
        return new FormFile($"video {index + 1}{(isDecrypted ? " decrypted" : "")}.{BattleVideo4.Extension}", video.Data.ToArray());
    }

    private void Import(int index, byte[] data)
    {
        if (!BattleVideo4.IsValid(data))
            throw Invalid("This is not a battle video of Platinum, HeartGold or SoulSilver.");
        var state = BattleVideo4.DetectEncryption(data);
        if (state == BattleVideo4DecryptionState.Invalid)
            throw Invalid("This battle video is damaged.");

        // The footer says which place of which save the data belongs to. The save finds the video by its key.
        var target = save.GetBattleVideo(index)!;
        var video = new BattleVideo4(data) { IsDecrypted = state == BattleVideo4DecryptionState.Decrypted };
        (video.Key, video.Magic, video.Revision, video.BlockSize, video.BlockID) =
            (target.Key, target.Magic, target.Revision, target.BlockSize, target.BlockID);
        video.RefreshChecksums();
        video.Encrypt();
        video.Data.CopyTo(target.Data);
        save.State.Edited = true;
    }
}
