using PKHeX.Core;

namespace PkhexBridge;

/// <summary>
/// The places on the Geonet globe of generations 4 and 5, from SAV_Geonet4.cs and SAV_UnityTower.cs. Generation 5 also
/// has a floor for each country in the Unity Tower.
/// </summary>
internal sealed class GeonetForm : SaveForm
{
    private sealed record Place(byte Country, byte Region, string Name);

    private const int MaxRegions = 64;

    private readonly IGeonet _geonet;
    private readonly UnityTower5? _tower;
    private readonly bool _hasCountry;
    private readonly bool _isCountryValid;
    private readonly List<ComboItem> _countries;
    private readonly List<Place> _places;

    public GeonetForm(SAV4 save) : this(new Geonet4(save), 4, LocaleNDS4.CountryCount, save.Country, save.Region)
    {
    }

    public GeonetForm(SAV5 save) : this(save.UnityTower, 5, LocaleNDS5.CountryCount, save.Country, save.Region) => _tower = save.UnityTower;

    private GeonetForm(IGeonet geonet, int generation, int countries, int country, int region)
    {
        _geonet = geonet;
        _hasCountry = country > 0;
        _isCountryValid = country > 0 && country <= countries && region is >= 0 and < MaxRegions;
        _countries = [.. Util.GetCountryRegionList($"gen{generation}_countries", GameInfo.CurrentLanguage).Skip(1)];
        _places = [.. _countries.SelectMany(item => GetPlaces(item, generation))];
        Pages = generation == 4 ? [new(Main, "Main")] : [new(Main, "Geonet"), new("tower", "Unity Tower")];
    }

    public override IReadOnlyList<PageInfo> Pages { get; }

    private static IEnumerable<Place> GetPlaces(ComboItem country, int generation)
    {
        var id = (byte)country.Value;
        var regions = generation == 4 ? LocaleNDS4.GetSubregionCount(id) : LocaleNDS5.GetSubregionCount(id);
        return regions == 0
            ? [new Place(id, 0, country.Text)]
            : Util.GetCountryRegionList($"gen{generation}_sr_{id:000}", GameInfo.CurrentLanguage).Skip(1)
                .Select(region => new Place(id, (byte)region.Value, $"{country.Text}, {region.Text}"));
    }

    private static readonly IReadOnlyList<ComboItem> Points =
    [
        new("None", (int)GeonetPoint.None), new("Blue", (int)GeonetPoint.Blue), new("Yellow", (int)GeonetPoint.Yellow), new("Red", (int)GeonetPoint.Red),
    ];

    public override void Finish() => (_geonet as Geonet4)?.Save();

    public override void Add(FormBuilder form, string page)
    {
        if (page == Main)
            AddGlobe(form);
        else if (page == "tower" && _tower is not null)
            AddTower(form, _tower);
        else
            throw NoPage();
    }

    private void AddActions(FormBuilder form, FormSection section)
    {
        section.Actions.Add(form.Action("legal", "Mark the places the games allow", () => Change(_geonet.SetAllLegal)));
        section.Actions.Add(form.Action("all", "Mark all places", () => Change(_geonet.SetAll)));
        section.Actions.Add(form.Action("none", "Clear", () => Change(_geonet.ClearAll), "Remove all marks except your own?"));
    }

    private void AddGlobe(FormBuilder form)
    {
        AddActions(form, form.Section("",
            form.Bool("globe", "The whole globe can be seen", _geonet.GlobalFlag, on => _geonet.GlobalFlag = on),
            FormBuilder.Info("marked", "Places marked", _places.Count(place => GetPoint(place) != GeonetPoint.None).ToString())));

        var table = form.Table("Places", "Mark");
        foreach (var place in form.Find(_places, place => place.Name))
        {
            table.Rows.Add(new FormRow(place.Name,
            [
                form.Choice($"place{place.Country}.{place.Region}", place.Name, (int)GetPoint(place), Points, point =>
                {
                    _geonet.SetCountrySubregion(place.Country, place.Region, (GeonetPoint)point);
                    if (_isCountryValid)
                        _geonet.SetSAVCountry(); // the game always shows where the player lives
                }),
            ]));
        }
    }

    private GeonetPoint GetPoint(Place place) => _geonet.GetCountrySubregion(place.Country, place.Region);

    private void AddTower(FormBuilder form, UnityTower5 tower)
    {
        AddActions(form, form.Section("",
            form.Bool("towerOpen", "The Unity Tower is open", tower.UnityTowerFlag, on => tower.UnityTowerFlag = on),
            FormBuilder.Info("floors", "Floors open", _countries.Count(country => tower.GetUnityTowerFloor((byte)country.Value)).ToString())));
        var table = form.Table("Floors", "Open");
        foreach (var country in form.Find(_countries, country => country.Text))
        {
            table.Rows.Add(new FormRow(country.Text,
                [form.Bool($"floor{country.Value}", country.Text, tower.GetUnityTowerFloor((byte)country.Value), on => tower.SetUnityTowerFloor((byte)country.Value, on))]));
        }
    }

    /// <summary>PKHeX also marks the player's own place, and fails if there is no such place.</summary>
    private void Change(Action change)
    {
        if (_hasCountry && !_isCountryValid)
            throw Invalid("The country of the trainer does not exist. Change it in the trainer editor first.");
        change();
    }
}
