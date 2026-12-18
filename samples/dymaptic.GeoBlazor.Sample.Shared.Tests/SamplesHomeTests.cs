using System.Text.RegularExpressions;
using dymaptic.GeoBlazor.Sample.Shared.Pages;
using dymaptic.GeoBlazor.Sample.Shared.Shared;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;


namespace dymaptic.GeoBlazor.Sample.Shared.Tests;

/// <summary>
///     The samples home page is the landing page of the site's Samples section. Its overview is built from the menu's
///     own list, its links into the rest of the site follow the host's site origin, and its catch-all route still
///     reports an unknown sample as not found.
/// </summary>
[TestClass]
public partial class SamplesHomeTests
{
    [TestMethod]
    public async Task TheOverviewListsEveryMenuSampleOnceUnderItsCategory()
    {
        string html = await RenderHomeAsync(siteOrigin: string.Empty, pageRoute: null);

        string overview = Overview().Match(html).Groups["body"].Value;
        Assert.IsFalse(string.IsNullOrEmpty(overview), "The page has no sample overview.");

        (string Category, string[] Hrefs)[] rendered = CategorySection().Matches(overview)
            .Select(section => (
                Category: Decode(section.Groups["title"].Value),
                Hrefs: Href().Matches(section.Groups["list"].Value).Select(link => link.Groups["href"].Value).ToArray()))
            .ToArray();

        (string Category, string[] Hrefs)[] menu = NavMenu.PagesByCategory
            .Select(group => (group.Category, group.Pages.Select(page => page.Href).ToArray()))
            .ToArray();

        string[] categorizedMenuHrefs = NavMenu.AllPages
            .Where(page => page.Category is not null)
            .Select(page => page.Href)
            .ToArray();

        CollectionAssert.AreEqual(menu.Select(group => group.Category).ToArray(),
            rendered.Select(group => group.Category).ToArray(), "The categories differ from the menu's.");

        for (int i = 0; i < menu.Length; i++)
        {
            CollectionAssert.AreEqual(menu[i].Hrefs, rendered[i].Hrefs,
                $"The '{menu[i].Category}' samples differ from the menu's.");
        }

        // Every categorized menu page is in exactly one group, so the overview cannot silently drop a sample whose
        // category is missing from the menu's group order.
        CollectionAssert.AreEquivalent(categorizedMenuHrefs, rendered.SelectMany(group => group.Hrefs).ToArray());
    }

    [TestMethod]
    public async Task LinksIntoTheSiteAreRelativeWhenTheSiteHostsTheSamples()
    {
        string html = await RenderHomeAsync(siteOrigin: string.Empty, pageRoute: null);

        StringAssert.Contains(html, "href=\"/docs/gettingStarted\" data-enhance-nav=\"false\"");
        StringAssert.Contains(html, "href=\"/docs/api/index\" data-enhance-nav=\"false\"");
        StringAssert.Contains(html, "href=\"/docs/v5ReleaseNotes\" data-enhance-nav=\"false\"");
        StringAssert.Contains(html, "href=\"/docs/v5MigrationGuide\" data-enhance-nav=\"false\"");
        StringAssert.DoesNotMatch(html, GeoBlazorHref(), "A link names a geoblazor.com host.");
    }

    [TestMethod]
    public async Task LinksIntoTheSiteAreAbsoluteOnAStandaloneSamplesHost()
    {
        string html = await RenderHomeAsync(SampleSiteLinks.GeoBlazorOrigin, pageRoute: null);

        StringAssert.Contains(html, "href=\"https://geoblazor.com/docs/gettingStarted\"");
        StringAssert.Contains(html, "href=\"https://geoblazor.com/docs/api/index\"");
    }

    [TestMethod]
    public async Task AnUnknownSampleRouteIsReportedAsNotFound()
    {
        TestNavigationManager navigation = new();

        await RenderHomeAsync(string.Empty, pageRoute: "no-such-sample", navigation);

        Assert.IsTrue(navigation.NotFoundRaised, "An unknown /samples/<route> rendered Home instead of a 404.");
    }

    [TestMethod]
    public async Task TheSamplesHomeIsNotReportedAsNotFound()
    {
        TestNavigationManager navigation = new();

        await RenderHomeAsync(string.Empty, pageRoute: null, navigation);

        Assert.IsFalse(navigation.NotFoundRaised);
    }

    private static async Task<string> RenderHomeAsync(string siteOrigin, string? pageRoute,
        TestNavigationManager? navigation = null)
    {
        ServiceCollection services = new();
        services.AddSingleton(new SampleSiteLinks(siteOrigin));
        services.AddSingleton<NavigationManager>(navigation ?? new TestNavigationManager());
        services.AddSingleton<ILoggerFactory>(NullLoggerFactory.Instance);

        await using ServiceProvider provider = services.BuildServiceProvider();
        await using HtmlRenderer renderer = new(provider, NullLoggerFactory.Instance);

        return await renderer.Dispatcher.InvokeAsync(async () =>
        {
            ParameterView parameters = ParameterView.FromDictionary(
                new Dictionary<string, object?> { [nameof(Home.PageRoute)] = pageRoute });

            return (await renderer.RenderComponentAsync<Home>(parameters)).ToHtmlString();
        });
    }

    private static string Decode(string text)
    {
        return System.Net.WebUtility.HtmlDecode(text).Trim();
    }

    [GeneratedRegex("""<div class="sample-categories"[^>]*>(?<body>.*?)</div>""", RegexOptions.Singleline)]
    private static partial Regex Overview();

    [GeneratedRegex("""<h3[^>]*>(?<title>.*?)</h3>\s*<ul[^>]*>(?<list>.*?)</ul>""", RegexOptions.Singleline)]
    private static partial Regex CategorySection();

    [GeneratedRegex("href=\"(?<href>[^\"]*)\"")]
    private static partial Regex Href();

    [GeneratedRegex("""href="https?://(?:[a-z0-9-]+\.)*geoblazor\.com""", RegexOptions.IgnoreCase)]
    private static partial Regex GeoBlazorHref();

    private sealed class TestNavigationManager : NavigationManager
    {
        public TestNavigationManager()
        {
            Initialize("https://localhost/", "https://localhost/samples");
            OnNotFound += (_, _) => NotFoundRaised = true;
        }

        public bool NotFoundRaised { get; private set; }

        protected override void NavigateToCore(string uri, NavigationOptions options)
        {
        }
    }
}
