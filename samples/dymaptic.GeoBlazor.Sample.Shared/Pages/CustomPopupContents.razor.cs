using dymaptic.GeoBlazor.Components;
using dymaptic.GeoBlazor.Components.Geometries;
using dymaptic.GeoBlazor.Components.Layers;
using dymaptic.GeoBlazor.Components.Views;
using dymaptic.GeoBlazor.Components.Widgets;
using dymaptic.GeoBlazor.Enums;
using dymaptic.GeoBlazor.Events;
using dymaptic.GeoBlazor.Model;
using dymaptic.GeoBlazor.Options;
using dymaptic.GeoBlazor.Results;
using dymaptic.GeoBlazor.Sample.Shared.Shared;
using dymaptic.GeoBlazor.Components.Logic;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;


namespace dymaptic.GeoBlazor.Sample.Shared.Pages;

public partial class CustomPopupContents
{
    public override List<NavMenu.PageLink> PageLinks =>
    [
        new("https://developers.arcgis.com/javascript/latest/sample-code/popup-customcontent/", "ArcGIS Maps SDK for JavaScript"),
        new("https://services.arcgis.com/V6ZHFr6zdgNZuVG0/arcgis/rest/services/OverlaySchools/FeatureServer/0", "Private and Public US Schools")
    ];

    public override string Description =>
        "This GeoBlazor sample, written in Blazor for .NET developers, demonstrates custom PopupTemplate content " +
        "elements from the ArcGIS Maps SDK for JavaScript exposed through GeoBlazor's CustomContent, PopupWidget, " +
        "and SearchWidget Razor components. The page shows a 2D topographic map of the contiguous United States " +
        "displaying a FeatureLayer of public and private schools by state. Clicking a state opens a docked popup " +
        "(pinned to the right edge) containing three custom content blocks: a GeoBlazor logo image at the top, an " +
        "embedded SearchWidget that lets the user search by state name within the layer, and a dynamically generated " +
        "HTML block that runs a server-side QueryService statistics query against a private-schools service and " +
        "summarizes elementary, secondary, and combined private-school counts and average enrollment for the " +
        "selected state. The sample is intended to demonstrate how to compose images, widgets, and code-driven HTML " +
        "inside a single popup using the CreatorFunction extension point.";

    [Inject]
    public required QueryService QueryService { get; set; }

    [Inject]
    public required IJSRuntime JsRuntime { get; set; }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        // SamplePage performs the GeoBlazor JavaScript handshake here.
        await base.OnAfterRenderAsync(firstRender);

        if (firstRender)
        {
            bool isDarkMode = await JsRuntime.InvokeIfConnectedAsync<bool>("isDarkMode");

            if (isDarkMode)
            {
                _logoUrl = "_content/dymaptic.GeoBlazor.Sample.Shared/images/GeoBlazor_by_dymaptic-Logo-400px.webp";
            }
        }
    }

    internal async Task<dymaptic.GeoBlazor.Interfaces.IPopupTemplateContentCreatorFunctionValue> GenerateContent(PopupTemplateCreatorEvent? creatorEvent)
    {
        // ArcGIS only hands the callback the state's outline when the popup template asks for it with
        // ReturnGeometry. Without a polygon the query below would have no area to restrict it, and would answer with
        // the national total, which looks plausible and is wrong for the selected state.
        if (creatorEvent?.Graphic?.Geometry is not Polygon statePolygon)
        {
            return (PopupTemplateContentCreated)"School statistics are unavailable because the selected state's outline was not provided.";
        }

        // fresh per popup: a state with no schools in a category must not show the previous state's value
        SchoolStatistics stats = new();

        try
        {
            StatisticDefinition levelCount = new("LEVEL_", "level_count",
                StatisticDefinitionStatisticType.Count);

            StatisticDefinition enrollmentAvg = new("ENROLLMENT", "enroll_avg",
                StatisticDefinitionStatisticType.Avg);

            Query queryObject = new(Geometry: statePolygon,
                GroupByFieldsForStatistics: ["LEVEL_"],
                OutFields: ["*"], SpatialRelationship: RestSpatialRelationship.Intersects,
                OutStatistics: [levelCount, enrollmentAvg]);

            FeatureSet? result = await ExecuteSchoolQuery(queryObject);

            if (result?.Features is null)
            {
                return (PopupTemplateContentCreated)string.Empty;
            }

            List<AttributesDictionary> featureAttributes = result
                .Features.Select(f => f.Attributes)
                .ToList();

            foreach (AttributesDictionary attributes in featureAttributes)
            {
                switch (attributes["LEVEL_"])
                {
                    case "Elementary":
                        stats.ElementaryCount = (int)ToDouble(attributes["level_count"]);
                        stats.ElementaryAverageEnrollment = ToDouble(attributes["enroll_avg"]);

                        break;
                    case "Secondary":
                        stats.SecondaryCount = (int)ToDouble(attributes["level_count"]);
                        stats.SecondaryAverageEnrollment = ToDouble(attributes["enroll_avg"]);

                        break;
                    case "Combined elementary and secondary":
                        stats.TotalCount = (int)ToDouble(attributes["level_count"]);
                        stats.TotalAverageEnrollment = ToDouble(attributes["enroll_avg"]);

                        break;
                }
            }
        }
        catch (Exception e)
        {
            Console.WriteLine(e);
        }

        return (PopupTemplateContentCreated)$"""
                There is a total of <b>{stats.ElementaryCount + stats.SecondaryCount + stats.TotalCount}</b> 
                private schools that reside within the state. Out of this total amount of private schools: 
                <ul><li><b>{stats.ElementaryCount}</b> were classified as elementary, with an average enrollment of 
                <b>{stats.ElementaryAvgFormatted}</b> students.</li>
                <li><b>{stats.SecondaryCount}</b> were classified as secondary, with an average enrollment of 
                <b>{stats.SecondaryAvgFormatted}</b> students.</li>
                <li><b>{stats.TotalCount}</b> were classified as both elementary and secondary, with an average enrollment of
                <b>{stats.TotalAvgFormatted} </b>students.</li></ul>
                """;
    }

    /// <summary>
    ///     Runs the statistics query against the private-schools service. A seam for the page's tests, which count
    ///     the requests a popup makes without reaching the service.
    /// </summary>
    internal virtual Task<FeatureSet?> ExecuteSchoolQuery(Query query)
    {
        return QueryService.ExecuteQueryJSON(_queryUrl, query);
    }

    // The service's JSON can reach the attributes as an integer or a floating-point number depending on the value, so a
    // cast to double would silently read an integer count as zero.
    private static double ToDouble(object? value)
    {
        return value is IConvertible convertible
            ? convertible.ToDouble(System.Globalization.CultureInfo.InvariantCulture)
            : 0;
    }

    private async Task OnSelectResult(SearchSelectResultEvent searchSelectResultEvent)
    {
        Graphic? resultGraphic = searchSelectResultEvent.Result?.Feature;
        if (resultGraphic is not null)
        {
            // we have to reload the graphic to ensure that the popup has refreshed and can be reused
            // if you check the ArcGIS JS sample, you can see that it won't work after the first search
            ViewHitTestResult? hitTestResult = await _mapView!.HitTest(((Polygon)resultGraphic.Geometry!).Extent!.Center!);

            await _mapView!.OpenPopup(new ViewPopupOpenOptions(Features: hitTestResult?.Results
                .Where(r => r is GraphicHit)
                .Select(g => ((GraphicHit)g).Graphic)
                .ToArray()));
        }

    }

    private MapView? _mapView;
    private FeatureLayer? _schoolsLayer;
    private PopupWidget? _popupWidget;
    private readonly string _queryUrl =
        "https://services.arcgis.com/V6ZHFr6zdgNZuVG0/arcgis/rest/services/PrivateSchools/FeatureServer/0";
    private string _logoUrl = "_content/dymaptic.GeoBlazor.Sample.Shared/images/GeoBlazor_by_dymaptic-Logo-400px-dark.webp";

    private record SchoolStatistics
    {
        public int ElementaryCount { get; set; }
        public int SecondaryCount { get; set; }
        public int TotalCount { get; set; }
        public double ElementaryAverageEnrollment { get; set; }
        public double SecondaryAverageEnrollment { get; set; }
        public double TotalAverageEnrollment { get; set; }
        public string ElementaryAvgFormatted =>
            ElementaryAverageEnrollment.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
        public string SecondaryAvgFormatted =>
            SecondaryAverageEnrollment.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
        public string TotalAvgFormatted =>
            TotalAverageEnrollment.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
    }
}