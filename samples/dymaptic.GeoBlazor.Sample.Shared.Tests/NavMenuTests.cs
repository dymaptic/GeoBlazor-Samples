using System.Text.RegularExpressions;
using dymaptic.GeoBlazor.Sample.Shared.Shared;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.JSInterop;


namespace dymaptic.GeoBlazor.Sample.Shared.Tests;

/// <summary>
///     The samples nav is prerendered, and a visitor can use it before the page is interactive, which on a WebAssembly
///     visit takes seconds. So the prerendered markup has to work on its own: every sample is a real link, the categories
///     are native <c>details</c> elements, and the current page's category starts open. These tests render the nav the
///     way the server prerenders it, with no interactivity.
/// </summary>
[TestClass]
public partial class NavMenuTests
{
    [TestMethod]
    public async Task EverySampleIsALinkInsideItsCategoryBeforeInteractivity()
    {
        string html = await RenderNavAsync("https://localhost/samples", hostRendersSiteHeader: false);

        (string Category, string[] Hrefs)[] rendered = Group().Matches(html)
            .Select(group => (
                Category: Decode(group.Groups["category"].Value),
                Hrefs: Href().Matches(group.Groups["list"].Value).Select(link => link.Groups["href"].Value).ToArray()))
            .ToArray();

        CollectionAssert.AreEqual(NavMenu.PagesByCategory.Select(group => group.Category).ToArray(),
            rendered.Select(group => group.Category).ToArray(), "The nav's categories are not native groups.");

        foreach ((string category, NavMenu.PageLink[] pages) in NavMenu.PagesByCategory)
        {
            CollectionAssert.AreEqual(pages.Select(page => page.Href).ToArray(),
                rendered.Single(group => group.Category == category).Hrefs,
                $"The '{category}' links are not all rendered before interactivity.");
        }

        Assert.AreEqual("false", Interactive().Match(html).Groups["value"].Value,
            "The nav should report that it is not interactive while prerendered.");
    }

    [TestMethod]
    public async Task OnlyTheCurrentSamplesCategoryStartsOpen()
    {
        NavMenu.PageLink current = NavMenu.PagesByCategory[1].Pages[0];

        string html = await RenderNavAsync($"https://localhost{current.Href}", hostRendersSiteHeader: false);

        string[] open = Group().Matches(html)
            .Where(group => group.Groups["open"].Success)
            .Select(group => Decode(group.Groups["category"].Value))
            .ToArray();

        CollectionAssert.AreEqual(new[] { current.Category }, open);
    }

    [TestMethod]
    public async Task NoCategoryStartsOpenOnTheSamplesHome()
    {
        string html = await RenderNavAsync("https://localhost/samples", hostRendersSiteHeader: false);

        Assert.IsFalse(Group().Matches(html).Any(group => group.Groups["open"].Success));
    }

    [TestMethod]
    public async Task TheNavStaysUnmarkedWhenNavigationStartsBeforeItsFirstAfterRender()
    {
        TestNavigationManager navigation = new("https://localhost/samples/navigation");
        TestNavMenu nav = NewNav(navigation, new RecordingJSRuntime());

        nav.InitializeForTest();
        navigation.NavigateTo("/samples/basemaps");
        await nav.AfterRenderForTestAsync(firstRender: true);

        Assert.IsFalse(nav.IsInteractive);
    }

    [TestMethod]
    public async Task TheNavStaysUnmarkedWhenNavigationStartsDuringItsRestore()
    {
        TestNavigationManager navigation = new("https://localhost/samples/navigation");
        RecordingJSRuntime jsRuntime = new(() => navigation.NavigateTo("/samples/basemaps"));
        TestNavMenu nav = NewNav(navigation, jsRuntime);

        nav.InitializeForTest();
        await nav.AfterRenderForTestAsync(firstRender: true);

        Assert.AreEqual("restoreSampleNav", jsRuntime.CalledIdentifier);
        Assert.IsFalse(nav.IsInteractive);
    }

    [TestMethod]
    public async Task TheNavRendersItsOwnHeaderOnAStandaloneHost()
    {
        string html = await RenderNavAsync("https://localhost/samples", hostRendersSiteHeader: false);

        StringAssert.Contains(html, "navbar__container");
        StringAssert.Contains(html, "id=\"samples-menu-items\"");
    }

    [TestMethod]
    public async Task TheNavLeavesTheHeaderToAHostThatRendersItsOwn()
    {
        string html = await RenderNavAsync("https://localhost/samples", hostRendersSiteHeader: true);

        Assert.IsFalse(html.Contains("navbar__container", StringComparison.Ordinal),
            "The samples rendered their own top menu under a host that supplies the site's.");
        StringAssert.Contains(html, "id=\"lower-nav-container\"");
    }

    private static async Task<string> RenderNavAsync(string uri, bool hostRendersSiteHeader)
    {
        ServiceCollection services = new();
        services.AddGeoBlazorSamples(hostRendersSiteHeader: hostRendersSiteHeader);
        services.AddSingleton<NavigationManager>(new TestNavigationManager(uri));
        services.AddSingleton<IJSRuntime, NoJSRuntime>();
        services.AddSingleton<ILoggerFactory>(NullLoggerFactory.Instance);

        await using ServiceProvider provider = services.BuildServiceProvider();
        await using HtmlRenderer renderer = new(provider, NullLoggerFactory.Instance);

        return await renderer.Dispatcher.InvokeAsync(async () =>
            (await renderer.RenderComponentAsync<NavMenu>()).ToHtmlString());
    }

    private static TestNavMenu NewNav(NavigationManager navigation, IJSRuntime jsRuntime)
    {
        return new TestNavMenu
        {
            NavigationManager = navigation,
            JsRuntime = jsRuntime,
            HostOptions = new SampleHostOptions()
        };
    }

    private static string Decode(string text)
    {
        return System.Net.WebUtility.HtmlDecode(text).Trim();
    }

    [GeneratedRegex("""<details class="nav-group-details" data-group="(?<category>[^"]*)"(?<open> open)?[^>]*>.*?</summary>(?<list>.*?)</details>""",
        RegexOptions.Singleline)]
    private static partial Regex Group();

    [GeneratedRegex("<a [^>]*href=\"(?<href>[^\"]*)\"")]
    private static partial Regex Href();

    [GeneratedRegex("""<nav aria-label="Samples" data-interactive="(?<value>[^"]*)"[^>]*>""")]
    private static partial Regex Interactive();

    private sealed class TestNavigationManager : NavigationManager
    {
        public TestNavigationManager(string uri = "https://localhost/samples")
        {
            Initialize("https://localhost/", uri);
        }

        protected override void NavigateToCore(string uri, NavigationOptions options)
        {
            Uri = ToAbsoluteUri(uri).ToString();
            NotifyLocationChanged(false);
        }
    }

    private sealed class TestNavMenu : NavMenu
    {
        public void InitializeForTest()
        {
            OnInitialized();
        }

        public Task AfterRenderForTestAsync(bool firstRender)
        {
            return OnAfterRenderAsync(firstRender);
        }
    }

#pragma warning disable BL0016
    private sealed class RecordingJSRuntime(Action? onRestore = null) : IJSRuntime
    {
        public string? CalledIdentifier { get; private set; }

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args)
        {
            HandleJsCall(identifier);

            return ValueTask.FromResult(default(TValue)!);
        }

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken,
            object?[]? args)
        {
            HandleJsCall(identifier);

            return ValueTask.FromResult(default(TValue)!);
        }

        private void HandleJsCall(string identifier)
        {
            if (identifier == "restoreSampleNav")
            {
                CalledIdentifier = identifier;
                onRestore?.Invoke();

                return;
            }

            throw new InvalidOperationException($"The nav called unexpected JS interop '{identifier}'.");
        }
    }
#pragma warning restore BL0016

    /// <summary>
    ///     Prerendering never calls into JavaScript, so any call is a test failure.
    /// </summary>
    private sealed class NoJSRuntime : IJSRuntime
    {
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args)
        {
            throw new InvalidOperationException($"The prerendered nav called '{identifier}'.");
        }

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken,
            object?[]? args)
        {
            throw new InvalidOperationException($"The prerendered nav called '{identifier}'.");
        }
    }
}
