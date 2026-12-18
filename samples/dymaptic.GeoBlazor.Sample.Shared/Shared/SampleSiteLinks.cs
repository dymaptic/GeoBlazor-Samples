namespace dymaptic.GeoBlazor.Sample.Shared.Shared;

/// <summary>
///     Builds links from the samples to GeoBlazor.com pages such as <c>/docs</c>, <c>/keys</c>, and <c>/blog</c>.
/// </summary>
/// <remarks>
///     GeoBlazor.com hosts the samples under <c>/samples</c>, so there a site link stays relative and works on whatever
///     host the site runs on, including a local or preview copy. The samples' own hosts (WebAssembly, the web app, and
///     MAUI) have no site pages, so they register <see cref="GeoBlazorOrigin" /> and get absolute links to the live
///     site. The default is the relative form, so a host that registers nothing renders the same links when prerendered
///     on the server and when running in WebAssembly.
/// </remarks>
public sealed class SampleSiteLinks
{
    /// <summary>
    ///     The live site's origin, for hosts that serve the samples without the site around them.
    /// </summary>
    public const string GeoBlazorOrigin = "https://geoblazor.com";

    /// <summary>
    ///     Creates the link builder for a host.
    /// </summary>
    /// <param name="siteOrigin">
    ///     An empty string when the samples are served by GeoBlazor.com itself, otherwise the origin of the site to
    ///     link to, such as <see cref="GeoBlazorOrigin" />.
    /// </param>
    public SampleSiteLinks(string siteOrigin = "")
    {
        SiteOrigin = siteOrigin.TrimEnd('/');
    }

    /// <summary>
    ///     The origin site links are built against, without a trailing slash. Empty when links are relative.
    /// </summary>
    public string SiteOrigin { get; }

    /// <summary>
    ///     The URL for a site-rooted path such as <c>/docs/gettingStarted</c>. A sample route, an absolute URL, or any
    ///     other value that is not a site-rooted path is returned unchanged.
    /// </summary>
    public string Href(string path)
    {
        bool isSiteRooted = path.StartsWith('/') && !path.StartsWith("//", StringComparison.Ordinal);

        if (!isSiteRooted || IsSampleRoute(path)) return path;

        return SiteOrigin + path;
    }

    private static bool IsSampleRoute(string path)
    {
        return path.Equals(SampleRoutes.Prefix, StringComparison.OrdinalIgnoreCase)
            || path.StartsWith($"{SampleRoutes.Prefix}/", StringComparison.OrdinalIgnoreCase)
            || path.StartsWith($"{SampleRoutes.Prefix}?", StringComparison.OrdinalIgnoreCase)
            || path.StartsWith($"{SampleRoutes.Prefix}#", StringComparison.OrdinalIgnoreCase);
    }
}
