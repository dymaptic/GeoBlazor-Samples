using System.Text.RegularExpressions;
using dymaptic.GeoBlazor.Sample.Shared.Shared;


namespace dymaptic.GeoBlazor.Sample.Shared.Tests;

/// <summary>
///     Links from the samples to GeoBlazor.com pages go through <see cref="SampleSiteLinks" />, so they stay relative
///     when the site hosts the samples and a local or preview copy of the site never sends a visitor to the live one.
/// </summary>
[TestClass]
public partial class SampleSiteLinksTests
{
    [TestMethod]
    [DataRow("/docs", "/docs")]
    [DataRow("/docs/authentication#arcgis-authentication", "/docs/authentication#arcgis-authentication")]
    [DataRow("/", "/")]
    public void SiteLinksAreRelativeByDefault(string path, string expected)
    {
        Assert.AreEqual(expected, new SampleSiteLinks().Href(path));
    }

    [TestMethod]
    [DataRow("/docs/widgets", "https://geoblazor.com/docs/widgets")]
    [DataRow("/keys", "https://geoblazor.com/keys")]
    [DataRow("/", "https://geoblazor.com/")]
    public void StandaloneHostsLinkToTheLiveSite(string path, string expected)
    {
        Assert.AreEqual(expected, new SampleSiteLinks(SampleSiteLinks.GeoBlazorOrigin).Href(path));
    }

    [TestMethod]
    [DataRow("/samples")]
    [DataRow("/samples/navigation")]
    [DataRow("/SAMPLES/navigation?x=1")]
    [DataRow("https://developers.arcgis.com/javascript/latest/")]
    [DataRow("//cdn.example.com/script.js")]
    [DataRow("source-code/Navigation")]
    public void SampleRoutesAndOtherURLsAreLeftAlone(string path)
    {
        Assert.AreEqual(path, new SampleSiteLinks(SampleSiteLinks.GeoBlazorOrigin).Href(path));
    }

    [TestMethod]
    public void TheOriginIsStoredWithoutATrailingSlash()
    {
        Assert.AreEqual("https://geoblazor.com/blog", new SampleSiteLinks("https://geoblazor.com/").Href("/blog"));
    }

    /// <summary>
    ///     Every absolute geoblazor.com URL in the samples' source is page metadata, which must name the canonical host
    ///     wherever the page is served. Anything else would be a link to the live site.
    /// </summary>
    [TestMethod]
    public void TheOnlyAbsoluteGeoBlazorURLsAreMetadata()
    {
        string source = Path.Combine(SampleRoutesTests.RepositoryRoot(), "samples", "dymaptic.GeoBlazor.Sample.Shared");

        string[] offenders = Directory.EnumerateFiles(source, "*.*", SearchOption.AllDirectories)
            .Where(file => file.EndsWith(".razor", StringComparison.Ordinal)
                || file.EndsWith(".cs", StringComparison.Ordinal))
            .Where(file => !IsBuildOutput(source, file))
            .SelectMany(file => File.ReadLines(file)
                .Select((line, index) => (File: file, Line: line, Number: index + 1)))
            .Where(entry => AbsoluteGeoBlazorURL().IsMatch(entry.Line) && !AllowedMetadata().IsMatch(entry.Line))
            .Select(entry => $"{Path.GetRelativePath(source, entry.File)}:{entry.Number}: {entry.Line.Trim()}")
            .ToArray();

        Assert.IsEmpty(offenders,
            $"Use SiteLink or SampleSiteLinks for these links to GeoBlazor.com:{Environment.NewLine}"
            + string.Join(Environment.NewLine, offenders));
    }

    private static bool IsBuildOutput(string root, string file)
    {
        string relative = Path.GetRelativePath(root, file);

        return relative.StartsWith($"bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
            || relative.StartsWith($"obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal);
    }

    [GeneratedRegex(@"https?://(?:[a-z0-9-]+\.)*geoblazor\.com", RegexOptions.IgnoreCase)]
    private static partial Regex AbsoluteGeoBlazorURL();

    /// <summary>
    ///     Open Graph and Twitter image tags, the JSON-LD graph's identifiers, and the live origin constant itself.
    /// </summary>
    [GeneratedRegex(
        @"<meta\s|\[""(?:@id|url|logo|about|publisher)""\]|const string GeoBlazorOrigin",
        RegexOptions.IgnoreCase)]
    private static partial Regex AllowedMetadata();
}
