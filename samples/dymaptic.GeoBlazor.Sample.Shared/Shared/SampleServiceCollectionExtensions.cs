using Microsoft.Extensions.DependencyInjection;


namespace dymaptic.GeoBlazor.Sample.Shared.Shared;

/// <summary>
///     Registers the services every samples host needs. Each host calls this instead of repeating the registrations,
///     so a host cannot quietly miss one and render a layout with no page state.
/// </summary>
public static class SampleServiceCollectionExtensions
{
    /// <summary>
    ///     Registers the per-circuit layout state, the sample source reader, the links to GeoBlazor.com, and the host's
    ///     layout options.
    /// </summary>
    /// <param name="services">The host's service collection.</param>
    /// <param name="siteOrigin">
    ///     Where links to GeoBlazor.com pages point. Leave it empty when GeoBlazor.com hosts the samples, so those links
    ///     stay relative; pass <see cref="SampleSiteLinks.GeoBlazorOrigin" /> from a host that serves the samples on
    ///     their own.
    /// </param>
    /// <param name="hostRendersSiteHeader">
    ///     True when the host renders the GeoBlazor.com site header above the samples, so the samples leave out their
    ///     own top menu. See <see cref="SampleHostOptions" />.
    /// </param>
    /// <remarks>
    ///     <see cref="LayoutService" /> is scoped because it holds state that belongs to one visitor. Registering it as
    ///     a singleton would let one circuit's current page and theme show up in another's.
    /// </remarks>
    public static IServiceCollection AddGeoBlazorSamples(this IServiceCollection services, string siteOrigin = "",
        bool hostRendersSiteHeader = false)
    {
        services.AddScoped<LayoutService>();
        services.AddSingleton<ISampleSourceProvider, SampleSourceProvider>();
        services.AddSingleton(new SampleSiteLinks(siteOrigin));
        services.AddSingleton(new SampleHostOptions(hostRendersSiteHeader));

        return services;
    }
}
