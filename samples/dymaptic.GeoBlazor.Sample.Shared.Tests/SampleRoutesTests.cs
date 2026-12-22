using System.Reflection;
using dymaptic.GeoBlazor.Sample.Server;
using dymaptic.GeoBlazor.Sample.Shared.Pages;
using dymaptic.GeoBlazor.Sample.Shared.Shared;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Http;


namespace dymaptic.GeoBlazor.Sample.Shared.Tests;

/// <summary>
///     The samples are served at <c>/samples</c> by their own hosts and by geoblazor.com, so a page that kept an
///     unprefixed route would work on one host and be missing on the other. These tests hold the prefix in place, and
///     hold the redirect table that keeps pre-prefix URLs working.
/// </summary>
[TestClass]
public class SampleRoutesTests
{
    [TestMethod]
    public void EveryPageIsUnderTheSamplesPrefix()
    {
        string[] templates = AllRouteTemplates();

        Assert.AreNotEqual(0, templates.Length, "No page routes were found at all.");

        string[] unprefixed = templates
            .Where(template => !IsUnderPrefix(template))
            .ToArray();

        Assert.IsEmpty(unprefixed,
            $"Pages that are not under {SampleRoutes.Prefix}: {string.Join(", ", unprefixed)}");
    }

    [TestMethod]
    public void EveryNavMenuLinkPointsAtAPageThatExists()
    {
        string[] templates = AllRouteTemplates();

        string[] dangling = NavMenu.AllPages
            .Select(page => page.Href)
            .Where(href => !templates.Any(template => TemplateServes(template, href)))
            .ToArray();

        Assert.IsEmpty(dangling, $"Nav links with no page behind them: {string.Join(", ", dangling)}");
    }

    [TestMethod]
    public void HrefBuildsAnApplicationAbsolutePath()
    {
        Assert.AreEqual("/samples/navigation", SampleRoutes.Href("navigation"));

        // The home entry in the nav menu is an empty slug, and it must not become /samples/ or /samples//.
        Assert.AreEqual(SampleRoutes.Prefix, SampleRoutes.Href(string.Empty));
        Assert.AreEqual(SampleRoutes.Prefix, SampleRoutes.Href(null));
        Assert.AreEqual(SampleRoutes.Prefix, SampleRoutes.Href("/"));

        // A slug that already carries the prefix must not have it added twice.
        Assert.AreEqual("/samples/navigation", SampleRoutes.Href("/samples/navigation"));
        Assert.AreEqual("/samples/navigation", SampleRoutes.Href("samples/navigation"));
    }

    [TestMethod]
    public void SlugStripsThePrefixQueryAndFragment()
    {
        Assert.AreEqual("navigation", SampleRoutes.Slug("https://host/samples/navigation"));
        Assert.AreEqual("navigation", SampleRoutes.Slug("https://host/samples/navigation?x=1#top"));
        Assert.AreEqual("source-code/Navigation", SampleRoutes.Slug("https://host/samples/source-code/Navigation"));
        Assert.AreEqual("living-atlas/2d/abc", SampleRoutes.Slug("/samples/living-atlas/2d/abc"));

        // The samples home is the prefix with nothing after it, in any of the shapes a host produces.
        Assert.AreEqual(string.Empty, SampleRoutes.Slug("https://host/samples"));
        Assert.AreEqual(string.Empty, SampleRoutes.Slug("https://host/samples/"));
        Assert.AreEqual(string.Empty, SampleRoutes.Slug("https://host/"));
        Assert.AreEqual(string.Empty, SampleRoutes.Slug(string.Empty));
    }

    [TestMethod]
    public void AnOldPathMapsToItsPageUnderThePrefix()
    {
        Assert.AreEqual("/samples", Mapped("/"));
        Assert.AreEqual("/samples/scene", Mapped("/scene"));
        Assert.AreEqual("/samples/source-code/Navigation", Mapped("/source-code/Navigation"));
        Assert.AreEqual("/samples/Navigation", Mapped("/Navigation"));
        Assert.AreEqual("/samples/scene", Mapped("/scene/"));
    }

    [TestMethod]
    public void EachRetiredPathMapsToItsReplacement()
    {
        Assert.AreEqual("/samples/widgets", Mapped("/pro-widgets"));
        Assert.AreEqual("/samples/bookmarks", Mapped("/pro-bookmarks"));
        Assert.AreEqual("/samples/edit-feature-data", Mapped("/editor"));
        Assert.AreEqual("/samples", Mapped("/token-refresh"));
    }

    [TestMethod]
    public void TheRestoredWebStyleSymbols3dSampleKeepsItsOwnPath()
    {
        Assert.AreEqual("/samples/web-style-symbols-3d", Mapped("/web-style-symbols-3d"));
    }

    [TestMethod]
    public void TheRedirectTableIgnoresCase()
    {
        Assert.AreEqual("/samples/widgets", Mapped("/Pro-Widgets"));

        // A page that was never renamed keeps the case the request used; the router's own matching ignores case too.
        Assert.AreEqual("/samples/SCENE", Mapped("/SCENE"));
    }

    [TestMethod]
    public void APathThatIsNotASamplePageIsLeftAlone()
    {
        // A path already under the prefix would otherwise redirect to itself forever.
        Assert.IsNull(LegacySampleRoutes.Map("/samples"));
        Assert.IsNull(LegacySampleRoutes.Map("/samples/navigation"));

        // The framework's own endpoints: the WebAssembly runtime, package content, and the circuit.
        Assert.IsNull(LegacySampleRoutes.Map("/_framework/blazor.web.js"));
        Assert.IsNull(LegacySampleRoutes.Map("/_content/dymaptic.GeoBlazor.Sample.Shared/css/site.css"));
        Assert.IsNull(LegacySampleRoutes.Map("/_blazor/negotiate"));

        // A host asset carries an extension in its last segment, which is the router's own nonfile rule.
        Assert.IsNull(LegacySampleRoutes.Map("/css/site.css"));
        Assert.IsNull(LegacySampleRoutes.Map("/favicon.ico"));
    }

    [TestMethod]
    public void AnOldLivingAtlasLinkKeepsItsEncodedUrlSegment()
    {
        // The old /living-atlas/{mapType}/{portalIdOrUrl} route accepted a URL as one encoded segment, so the decoded
        // last segment carries dots. A request's own query string arrives separately, which is why the encoded segment
        // is what this test asserts on. PathString keeps the escapes it was handed, so the assertion is on the shape
        // rather than on a decoded value.
        PathString encoded = "/living-atlas/2d/https%3A%2F%2Fwww.arcgis.com%2Fhome%2Fitem.html%3Fid%3Dabc";

        // PathString decodes what a path may legally carry and leaves the rest escaped, so the assertion is that the
        // mapper prepends the prefix to exactly the segment value it was given.
        string segment = encoded.Value ?? string.Empty;

        Assert.AreEqual(SampleRoutes.Prefix + segment, Mapped(segment));
    }

    [TestMethod]
    public void APageLikePathThatIsNotARetiredRouteStillMovesUnderThePrefix()
    {
        // The fallback exists so an unlisted sample page written against the pre-prefix site still lands somewhere
        // useful. It is also why the middleware belongs on a host that serves nothing but samples.
        Assert.AreEqual("/samples/health", Mapped("/health"));
        Assert.AreEqual("/samples/keys", Mapped("/keys"));
    }

    [TestMethod]
    public void NoSampleLinkResolvesToTheHostRoot()
    {
        // An empty href resolves against <base href="/">, which is the samples' own home only on a host that serves
        // nothing else. On geoblazor.com the root is the site's home page, so such a link leaves the samples.
        string source = Path.Combine(RepositoryRoot(), "samples", "dymaptic.GeoBlazor.Sample.Shared");

        string[] offenders = Directory.EnumerateFiles(source, "*.razor", SearchOption.AllDirectories)
            .Where(file => File.ReadAllText(file).Contains("href=\"\"", StringComparison.Ordinal))
            .Select(file => Path.GetRelativePath(source, file))
            .ToArray();

        Assert.IsEmpty(offenders, $"Links with an empty href: {string.Join(", ", offenders)}");
    }

    private static string Mapped(string path)
    {
        return LegacySampleRoutes.Map(path)?.Value ?? string.Empty;
    }

    private static string[] AllRouteTemplates()
    {
        return typeof(NotFound).Assembly.GetExportedTypes()
            .SelectMany(type => type.GetCustomAttributes<RouteAttribute>())
            .Select(attribute => attribute.Template)
            .ToArray();
    }

    private static bool IsUnderPrefix(string template)
    {
        // A plain StartsWith would also accept /samplesfoo.
        return template.Equals(SampleRoutes.Prefix, StringComparison.Ordinal)
            || template.StartsWith($"{SampleRoutes.Prefix}/", StringComparison.Ordinal);
    }

    /// <summary>
    ///     A route serves a href when it is that path, or when it is that path followed by a parameter.
    /// </summary>
    private static bool TemplateServes(string template, string href)
    {
        return template.Equals(href, StringComparison.Ordinal)
            || template.StartsWith($"{href}/{{", StringComparison.Ordinal);
    }

    internal static string RepositoryRoot()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);

        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "samples.slnx")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName
            ?? throw new DirectoryNotFoundException("No samples.slnx above the test output folder.");
    }
}
