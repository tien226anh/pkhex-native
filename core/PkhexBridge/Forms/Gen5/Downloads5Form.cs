using System.Buffers.Binary;
using PKHeX.Core;

namespace PkhexBridge;

/// <summary>What the games of generation 5 downloaded or recorded, from SAV_DLC5.cs.</summary>
internal sealed class Downloads5Form(SAV5 save) : SaveForm
{
    private const string VideoPage = "videos", TournamentPage = "tournaments", MoviePage = "movies", OtherPage = "other";
    private const int Videos = 4;

    /// <summary>Sizes of files from the events, which are a bit different from the place in the save.</summary>
    private const int EventTournamentSize = 0x1314, EventMusicalSize = 0x17D78, EventDexSkinSize = 0x6200;

    private readonly SAV5B2W2? _b2w2 = save as SAV5B2W2;

    public override IReadOnlyList<PageInfo> Pages { get; } =
    [
        new(Main, "C-Gear Skin"), new(VideoPage, "Battle Videos"),
        .. save is SAV5B2W2 ? new PageInfo[] { new(TournamentPage, "PWT"), new(MoviePage, "Pokéstar Movies") } : [],
        new(OtherPage, "Other"),
    ];

    public override void Add(FormBuilder form, string page)
    {
        if (page == Main)
            AddCGear(form);
        else if (page == VideoPage)
            AddVideos(form);
        else if (page.StartsWith("video:"))
            AddTeams(form, GetNumber(page, Videos));
        else if (page == TournamentPage && _b2w2 is not null)
            AddTournaments(form, _b2w2);
        else if (page == MoviePage && _b2w2 is not null)
            AddMovies(form, _b2w2);
        else if (page == OtherPage)
            AddOther(form);
        else
            throw NoPage();
    }

    private static bool IsEmpty(Memory<byte> data) => !data.Span.ContainsAnyExcept<byte>(0, byte.MaxValue);

    /// <summary>Takes a file of the right size, or of the size that the files of the events have.</summary>
    private static byte[] CheckSize(byte[] data, int size, int otherSize = -1)
    {
        if (data.Length != size && data.Length != otherSize)
            throw Invalid($"The file must have {size} bytes, not {data.Length}.");
        Array.Resize(ref data, size);
        return data;
    }

    private static void AddFile(FormBuilder form, FormSection section, string id, Memory<byte> content, string fileName, Action<byte[]> import, int otherSize = -1)
    {
        section.Actions.Add(form.ImportAction($"{id}Import", "Import", (_, data) => import(CheckSize(data, content.Length, otherSize))));
        if (!IsEmpty(content))
            section.Actions.Add(form.ExportAction($"{id}Export", "Export", () => new FormFile(fileName, content.ToArray())));
    }

    // C-Gear skin

    private const int Width = CGearBackground.Width, Height = CGearBackground.Height;
    private const int MaxColors = 16, MaxTiles = 255;

    private CGearBackground Wrap(byte[] data) => _b2w2 is null ? new CGearBackgroundBW(data) : new CGearBackgroundB2W2(data);

    private void AddCGear(FormBuilder form)
    {
        var skin = Wrap(save.CGearSkinData.ToArray());
        var pixels = skin.IsUninitialized ? null : TryDraw(skin);
        if (pixels is null)
            form.Lines("", [skin.IsUninitialized ? "There is no skin in this save." : "This skin is damaged and cannot be shown."]);
        var section = form.Section();
        if (pixels is not null)
            section.Fields.Add(form.Picture("skin", "C-Gear skin", Canvas.Of(pixels, Width, Height)));

        section.Actions.Add(form.ColorPictureAction("picture", "Import a picture", ImportSkin));
        section.Actions.Add(form.ImportAction("import", "Import a skin file", (_, data) => ImportSkin(data)));
        if (pixels is not null)
            section.Actions.Add(form.ExportAction("exportPicture", "Export as a picture", () => new FormFile("C-Gear Skin.png", Png.Create(pixels, Width, Height))));
        if (!skin.IsUninitialized)
        {
            section.Actions.Add(form.ExportAction("export", "Export as a skin file", () =>
                new FormFile($"C-Gear Skin.{(_b2w2 is null ? CGearBackgroundBW.Extension : CGearBackgroundB2W2.Extension)}", skin.Data.ToArray())));
        }
        form.Lines("Pictures for a skin", [$"They have {Width} × {Height} pixels, up to {MaxColors} colours, and up to {MaxTiles} different squares of 8 × 8 pixels."]);
    }

    /// <summary>The numbers in a damaged skin can point outside of it.</summary>
    private static byte[]? TryDraw(CGearBackground skin)
    {
        try
        {
            return skin.GetImageData();
        }
        catch (ArgumentOutOfRangeException)
        {
            return null;
        }
    }

    private void ImportSkin(byte[] pixels, int width, int height)
    {
        if (width != Width || height != Height)
            throw Invalid($"The picture must have {Width} × {Height} pixels, not {width} × {height}.");

        // The game has fewer shades than a picture, so similar colours may become the same.
        HashSet<ushort> colors = [];
        for (var i = 0; i < pixels.Length; i += 4)
        {
            var color = Color15Bit.GetColorCompress(BinaryPrimitives.ReadInt32LittleEndian(pixels.AsSpan(i)));
            colors.Add(color);
            BinaryPrimitives.WriteInt32LittleEndian(pixels.AsSpan(i), Color15Bit.GetColorExpand(color));
        }
        if (colors.Count > MaxColors)
            throw Invalid($"The picture has {colors.Count} colours, but a skin can only have {MaxColors}.");

        var skin = Wrap(new byte[CGearBackground.SIZE]);
        skin.SetImageData(pixels);
        // PKHeX miscounts the squares by one, so compare the result instead.
        if (TryDraw(skin) is not { } drawn || !drawn.AsSpan().SequenceEqual(pixels))
            throw Invalid($"The picture is too detailed: it has more than {MaxTiles} different squares of 8 × 8 pixels.");
        save.SetCGearSkin(skin.Data);
    }

    /// <summary>Black and White number the squares in another way than Black 2 and White 2, so files of the others need a conversion.</summary>
    private void ImportSkin(byte[] data)
    {
        var skin = Wrap(CheckSize(data, CGearBackground.SIZE));
        if (skin.IsUninitialized)
            throw Invalid("This file is empty.");
        var isBlackWhite = PaletteTileSelection.IsPaletteShiftFormat(skin.Arrange);
        try
        {
            if (_b2w2 is null && !isBlackWhite)
                PaletteTileSelection.ConvertToShiftFormat<CGearBackgroundBW>(skin.Arrange);
            else if (_b2w2 is not null && isBlackWhite)
                PaletteTileSelection.ConvertFromShiftFormat(skin.Arrange);
        }
        catch (ArgumentException)
        {
            throw Invalid("This file is not a C-Gear skin.");
        }
        if (TryDraw(skin) is null)
            throw Invalid("This file is not a C-Gear skin.");
        save.SetCGearSkin(skin.Data);
    }

    // Battle videos

    /// <summary>A copy, because reading one decrypts it.</summary>
    private BattleVideo5 GetVideo(int index) => new(save.GetBattleVideo(index).ToArray());

    private void AddVideos(FormBuilder form)
    {
        for (var i = 0; i < Videos; i++)
        {
            var index = i;
            var video = GetVideo(i);
            var name = i == 0 ? "Your own video" : $"Downloaded video {i}";
            var section = form.Section(name, video.IsUninitialized
                ? FormBuilder.Info($"video{i}", "Players", "Empty")
                : FormBuilder.Link($"video:{i}", "Teams", video.GetTrainerNames()));
            section.Actions.Add(form.ImportAction($"video{i}Import", "Import", (_, data) => ImportVideo(index, data)));
            if (video.IsUninitialized)
                continue;
            section.Actions.Add(form.ExportAction($"video{i}Export", "Export", () => ExportVideo(index, name, false)));
            section.Actions.Add(form.ExportAction($"video{i}ExportDecrypted", "Export decrypted", () => ExportVideo(index, name, true)));
        }
    }

    private FormFile ExportVideo(int index, string name, bool isDecrypted)
    {
        var data = save.GetBattleVideo(index).ToArray();
        if (isDecrypted)
            new BattleVideo5(data).Decrypt();
        return new FormFile($"{name}{(isDecrypted ? " decrypted" : "")}.{BattleVideo5.Extension}", data);
    }

    private void ImportVideo(int index, byte[] data)
    {
        data = CheckSize(data, BattleVideo5.SIZE);
        var video = new BattleVideo5(data) { IsDecrypted = BattleVideo5.GetIsDecrypted(data) };
        if (video.IsUninitialized)
            throw Invalid("This battle video is empty.");
        video.Decrypt();
        if (!BattleVideo5.GetIsDecrypted(data))
            throw Invalid("This is not a battle video of generation 5, or it is damaged.");
        video.RefreshChecksums();
        video.Encrypt();
        save.SetBattleVideo(index, data);
    }

    private void AddTeams(FormBuilder form, int index)
    {
        var video = GetVideo(index);
        if (video.IsUninitialized)
            throw NoPage();
        (form.Title, form.Parent) = (index == 0 ? "Your own video" : $"Downloaded video {index}", VideoPage);
        var names = Enumerable.Range(0, 4).Select(video.GetTrainerName).ToList();
        video.Decrypt();
        for (var player = 0; player < names.Count; player++)
        {
            var team = ReadTeam(player switch { 0 => video.Team1, 1 => video.Team2, 2 => video.Team3, _ => video.Team4 });
            if (team.Count > 0)
                form.Lines($"Player {player + 1}: {(string.IsNullOrWhiteSpace(names[player]) ? "unknown" : names[player])}", [.. team.Select(PokemonText.Describe)]);
        }
    }

    /// <summary>PKHeX looks for the Pokémon at the names of the players, so its own method finds none.</summary>
    private static List<PK5> ReadTeam(ReadOnlySpan<byte> team)
    {
        var count = Math.Min(BinaryPrimitives.ReadUInt16LittleEndian(team[2..]), (ushort)6);
        List<PK5> result = [];
        for (var i = 0; i < count; i++)
        {
            var pk = new PK5();
            BattleVideo5.InflateToPK5(team.Slice(4 + (i * BattleVideo5.SizeVideoPoke), BattleVideo5.SizeVideoPoke), pk.Data);
            if (pk.Species != 0)
                result.Add(pk);
        }
        return result;
    }

    // Black 2 and White 2

    private static void AddTournaments(FormBuilder form, SAV5B2W2 save)
    {
        for (var i = 0; i < SAV5B2W2.PWTCount; i++)
        {
            var index = i;
            var content = save.GetPWT(i);
            var tournament = new WorldTournament5(content);
            var section = form.Section($"Tournament {i + 1}");
            if (IsEmpty(content))
            {
                section.Fields.Add(FormBuilder.Info($"name{i}", "Name", "Empty"));
            }
            else
            {
                section.Fields.Add(FormBuilder.Info($"name{i}", "Name", tournament.Name));
                section.Fields.Add(FormBuilder.Info($"description{i}", "Description", tournament.Description));
                section.Fields.Add(FormBuilder.Info($"about{i}", "Rules", tournament.About));
            }
            var name = tournament.Name.Trim();
            AddFile(form, section, $"pwt{i}", content, $"{(name.Length == 0 || IsEmpty(content) ? $"PWT {i + 1}" : name)}.{WorldTournament5.Extension}", data => save.SetPWT(index, data), EventTournamentSize);
        }
    }

    private static void AddMovies(FormBuilder form, SAV5B2W2 save)
    {
        for (var i = 0; i < SAV5B2W2.PokestarCount; i++)
        {
            var index = i;
            var content = save.GetPokestarMovie(i);
            var section = form.Section($"Movie {i + 1}", FormBuilder.Info($"movie{i}", "Content", IsEmpty(content) ? "Empty" : "A movie"));
            AddFile(form, section, $"movie{i}", content, $"Movie {i + 1}.{PokestarMovie5.Extension}", data => save.SetPokestarMovie(index, data));
        }
    }

    // Other

    private void AddOther(FormBuilder form)
    {
        var musical = save.MusicalDownloadData;
        var name = save.Musical.MusicalName;
        var show = form.Section("Musical show",
            FormBuilder.Info("musicalContent", "Content", IsEmpty(musical) ? "Empty" : "A show"),
            form.Text("musicalName", "Name", name, Musical5.MusicalNameMaxLength, text =>
            {
                if (text != name)
                    save.Musical.MusicalName = text;
            }));
        show.Actions.Add(form.ImportAction("musicalImport", "Import", (fileName, data) =>
        {
            save.SetMusical(CheckSize(data, musical.Length, EventMusicalSize));
            save.Musical.MusicalName = IsEmpty(musical) ? "" : GetMusicalName(fileName);
        }));
        if (!IsEmpty(musical))
            show.Actions.Add(form.ExportAction("musicalExport", "Export", () => new FormFile($"{(name.Length == 0 ? "Musical Show" : name)}.{MusicalShow5.Extension}", musical.ToArray())));

        var skin = save.PokedexSkinData;
        AddFile(form, form.Section("Pokédex skin", FormBuilder.Info("dexSkin", "Content", IsEmpty(skin) ? "Empty" : "A skin")), "dexSkin", skin,
            $"Pokédex Skin.{PokeDexSkin5.Extension}", data => save.SetPokeDexSkin(data), EventDexSkinSize);

        var test = save.BattleTest;
        var battle = new BattleTest5(test);
        AddFile(form, form.Section("Battle Test", FormBuilder.Info("battleTest", "Content", battle switch
        {
            { IsUninitialized: true } => "Empty",
            _ when battle.GetScriptResultIsValid() == 0 => "A test that was played already",
            { IsDoubles: true } => "A Double Battle",
            _ => "A Single Battle",
        })), "battleTest", test, $"Battle Test.{BattleTest5.Extension}", ImportBattleTest);

        AddLink(1, save.Link1Data, data => save.SetLink1Data(data));
        AddLink(2, save.Link2Data, data => save.SetLink2Data(data));

        void AddLink(int number, Memory<byte> content, Action<byte[]> set) =>
            AddFile(form, form.Section($"Memory Link {number}", FormBuilder.Info($"link{number}", "Content", IsEmpty(content) ? "Empty" : "Memories of an older game")),
                $"link{number}", content, $"Memory Link {number}.ml5", set);
    }

    /// <summary>The game only offers a test that nobody has played yet.</summary>
    private void ImportBattleTest(byte[] data)
    {
        var test = new BattleTest5(data);
        if (!test.IsUninitialized)
        {
            test.Magic = BattleTest5.Sentinel;
            test.RefreshChecksums();
        }
        save.SetBattleTest(data);
    }

    /// <summary>Files of the events have names like "0001 - Name of the Show (ENG).pms".</summary>
    private static string GetMusicalName(string fileName)
    {
        var name = Path.GetFileNameWithoutExtension(fileName).Trim();
        var number = name.LastIndexOf(" - ", StringComparison.Ordinal);
        if (number >= 0 && number + 3 < name.Length)
            name = name[(number + 3)..].Trim();
        var language = name.LastIndexOf(" (", StringComparison.Ordinal);
        if (language > 0 && name[^1] == ')' && name[(language + 2)..^1] is { Length: >= 2 and <= 5 } tag && tag.All(char.IsAsciiLetterUpper))
            name = name[..language].TrimEnd();
        return name.Length <= Musical5.MusicalNameMaxLength ? name : name[..Musical5.MusicalNameMaxLength].TrimEnd();
    }
}
