using PKHeX.Core;

namespace PkhexBridge;

/// <summary>The picture that Pokémon Box Ruby and Sapphire can use as a wallpaper, from SAVEditor.cs.</summary>
internal sealed class WallpaperForm(SAV3RSBox save) : SaveForm
{
    public override void Add(FormBuilder form, string page)
    {
        if (page != Main)
            throw NoPage();
        const int width = SAV3RSBox.WP_WIDTH, height = SAV3RSBox.WP_HEIGHT;
        if (!save.MyWallpaperEnabled && !save.MyWallpaper.ContainsAnyExcept<byte>(0))
        {
            form.Lines("My Wallpaper", ["This save has no wallpaper of its own."]);
            return;
        }
        form.Section("My Wallpaper", FormBuilder.Info("size", "Size", $"{width} × {height}")).Actions.Add(
            form.ExportAction("export", "Export as a picture", () => new FormFile("My Wallpaper.png", Png.Create(CMPR.Decompress(save.MyWallpaper, width, height), width, height))));
    }
}
