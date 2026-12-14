namespace dymaptic.GeoBlazor.Sample.Server;

/// <summary>
///     Settings for the samples' cross-origin proxy, bound from the <c>Samples:Proxy</c> configuration section.
/// </summary>
/// <remarks>
///     The proxy began as an open forwarder inside a host that served nothing but samples. It now shares an origin with
///     account and staff sessions, so it forwards only to hosts named here. <see cref="AllowedHosts" /> is the allow
///     list; everything else is refused.
/// </remarks>
public sealed class SampleProxyOptions
{
    /// <summary>
    ///     The configuration section these settings bind from.
    /// </summary>
    public const string SectionName = "Samples:Proxy";

    /// <summary>
    ///     The upstream host names the proxy may reach, matched exactly and ignoring case. A sample page that names a
    ///     host missing from this list fails with 403 until the host is added.
    /// </summary>
    /// <remarks>
    ///     The default is the set of hosts the sample pages name, so a host needs no configuration to work. The
    ///     samples' build pipeline rewrites <c>appsettings.json</c> from scratch on every deploy, so a list that lived
    ///     only in that file would silently empty itself in production; override this in configuration only when a
    ///     deployment needs a narrower set. Add a host here when a new sample page reaches a new service, and run the
    ///     page with <see cref="Enforce" /> off to discover the names.
    /// </remarks>
    public string[] AllowedHosts { get; set; } = [.. defaultAllowedHosts];

    /// <summary>
    ///     Whether the allow list and the response checks are enforced. Setting this to <see langword="false" /> turns
    ///     them into log warnings, which is how a new sample page reveals the host it needs without breaking the page.
    /// </summary>
    public bool Enforce { get; set; } = true;

    /// <summary>
    ///     How many proxy requests one client address may make inside <see cref="WindowSeconds" />. A map page asks for
    ///     a tile at a time, so the default is generous enough for a pan or a zoom and still bounds a runaway page.
    /// </summary>
    public int PermitLimit { get; set; } = 1200;

    /// <summary>
    ///     The length of the fixed rate-limit window, in seconds.
    /// </summary>
    public int WindowSeconds { get; set; } = 60;

    /// <summary>
    ///     Every host the sample pages reach through the proxy: the WFS, WMS, WMTS, WCS, and OGC API Features services,
    ///     the USGS GeoJSON feeds, and the French address lookup.
    /// </summary>
    private static readonly string[] defaultAllowedHosts =
    [
        "dservices1.arcgis.com",
        "earthquake.usgs.gov",
        "www.ign.es",
        "ows.terrestris.de",
        "data.gns.cri.nz",
        "api-features.hidrografico.pt",
        "geoportal.statistics.gov.uk",
        "api-adresse.data.gouv.fr",
        "ogcapi.hidrografico.pt"
    ];
}
