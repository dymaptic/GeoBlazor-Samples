using System.Diagnostics.CodeAnalysis;
using dymaptic.GeoBlazor.Components;
using dymaptic.GeoBlazor.Components.Geometries;
using dymaptic.GeoBlazor.Events;
using dymaptic.GeoBlazor.Model;
using dymaptic.GeoBlazor.Sample.Shared.Pages;


// The assembly holds one test class covering one page, so parallelizing it would buy nothing. This attribute's
// scope is the assembly: when a second test class arrives, decide again instead of inheriting this.
[assembly: DoNotParallelize]


namespace dymaptic.GeoBlazor.Sample.Shared.Tests;

/// <summary>
///     The custom popup page asks the private-schools service for statistics inside the selected state's polygon.
///     These tests replace the service with a recorder, so what the page asks and what it shows are both visible.
/// </summary>
[TestClass]
public class CustomPopupContentsTests
{
    private const string MissingOutline = "School statistics are unavailable";
    private const string Elementary = "Elementary";
    private const string Secondary = "Secondary";
    private const string Combined = "Combined elementary and secondary";

    [TestMethod]
    public async Task AMissingGraphicIssuesNoSchoolRequest()
    {
        RecordingPage page = new();

        string html = await Render(page, new PopupTemplateCreatorEvent(null!));

        Assert.IsEmpty(page.Queries);
        Assert.Contains(MissingOutline, html);
    }

    [TestMethod]
    public async Task AGraphicWithNoGeometryIssuesNoSchoolRequest()
    {
        RecordingPage page = new();

        string html = await Render(page, new PopupTemplateCreatorEvent(new Graphic()));

        Assert.IsEmpty(page.Queries);
        Assert.Contains(MissingOutline, html);
    }

    [TestMethod]
    public async Task APointGeometryIssuesNoSchoolRequest()
    {
        RecordingPage page = new();

        string html = await Render(page, new PopupTemplateCreatorEvent(new Graphic(new Point(-150, 64))));

        Assert.IsEmpty(page.Queries);
        Assert.Contains(MissingOutline, html);
    }

    [TestMethod]
    public async Task APolygonIsTheQueryGeometryAndNothingIsRequestedWithoutIt()
    {
        RecordingPage page = new() { Rows = [Row(Elementary, 23, 49)] };
        Polygon alaska = Outline();

        await Render(page, new PopupTemplateCreatorEvent(new Graphic(alaska)));

        Assert.HasCount(1, page.Queries);
        Assert.AreSame(alaska, page.Queries[0].Geometry);
    }

    [TestMethod]
    public async Task ConsecutiveStatesShowTheirOwnNumbers()
    {
        RecordingPage page = new();
        page.Rows = [Row(Elementary, 23, 49.4), Row(Secondary, 2, 44), Row(Combined, 18, 137)];

        string alaska = await Render(page, new PopupTemplateCreatorEvent(new Graphic(Outline())));

        page.Rows = [Row(Elementary, 137, 160), Row(Secondary, 18, 398), Row(Combined, 44, 138)];

        string kansas = await Render(page, new PopupTemplateCreatorEvent(new Graphic(Outline())));

        Assert.Contains("<b>43</b>", alaska);
        Assert.Contains("<b>23</b> were classified as elementary", alaska);
        Assert.Contains("<b>2</b> were classified as secondary", alaska);
        Assert.Contains("<b>18</b> were classified as both", Collapse(alaska));
        Assert.Contains("<b>199</b>", kansas);
        Assert.Contains("<b>137</b> were classified as elementary", kansas);
        Assert.DoesNotContain("<b>43</b>", kansas);
    }

    [TestMethod]
    public async Task AStateMissingACategoryShowsZeroNotThePreviousStatesValue()
    {
        RecordingPage page = new();
        page.Rows = [Row(Elementary, 918, 100), Row(Secondary, 80, 242), Row(Combined, 366, 240)];

        await Render(page, new PopupTemplateCreatorEvent(new Graphic(Outline())));

        page.Rows = [Row(Elementary, 5, 30)];

        string html = Collapse(await Render(page, new PopupTemplateCreatorEvent(new Graphic(Outline()))));

        Assert.Contains("<b>5</b>", html);
        Assert.Contains("<b>0</b> were classified as secondary", html);
        Assert.Contains("<b>0</b> were classified as both", html);
    }

    [TestMethod]
    public async Task IntegerAndFloatingPointCountsBothRead()
    {
        RecordingPage page = new();
        page.Rows = [Row(Elementary, 7, 100), Row(Secondary, 3.0, 50.0)];

        string html = Collapse(await Render(page, new PopupTemplateCreatorEvent(new Graphic(Outline()))));

        Assert.Contains("<b>7</b> were classified as elementary", html);
        Assert.Contains("<b>3</b> were classified as secondary", html);
    }

    private static async Task<string> Render(RecordingPage page, PopupTemplateCreatorEvent creatorEvent)
    {
        var content = await page.GenerateContent(creatorEvent);

        return ((PopupTemplateContentCreated)content).PopupTemplateContentCreatedString ?? string.Empty;
    }

    private static string Collapse(string html)
    {
        return System.Text.RegularExpressions.Regex.Replace(html, @"\s+", " ");
    }

    private static Polygon Outline()
    {
        MapPath ring = [new MapPoint(-150, 60), new MapPoint(-150, 70), new MapPoint(-140, 70), new MapPoint(-150, 60)];

        return new Polygon([ring]);
    }

    // The parameters are object on purpose: a double parameter would turn the integer literals in the tests into
    // doubles, and IntegerAndFloatingPointCountsBothRead would stop exercising the integer path.
    private static Graphic Row(string level, object count, object average)
    {
        return new Graphic(attributes: new AttributesDictionary(new Dictionary<string, object?>
        {
            ["LEVEL_"] = level,
            ["level_count"] = count,
            ["enroll_avg"] = average
        }));
    }

    private sealed class RecordingPage : CustomPopupContents
    {
        // GenerateContent never touches the page's injected services, so the recorder sets them to null! rather
        // than standing up a JS runtime and a layout service it would not use.
        [SetsRequiredMembers]
        public RecordingPage()
        {
            LayoutService = null!;
            NavigationManager = null!;
            QueryService = null!;
            JsRuntime = null!;
            JavaScriptRuntime = null!;
            JsModuleManager = null!;
        }

        public List<Query> Queries { get; } = [];
        public Graphic[] Rows { get; set; } = [];

        internal override Task<FeatureSet?> ExecuteSchoolQuery(Query query)
        {
            Queries.Add(query);

            return Task.FromResult<FeatureSet?>(new FeatureSet(Features: Rows));
        }
    }
}
