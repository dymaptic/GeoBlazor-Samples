using Microsoft.Extensions.DependencyInjection;


namespace dymaptic.GeoBlazor.Sample.Shared.Shared;

/// <summary>
///     Registers the services every samples host needs. Each host calls this instead of repeating the two registrations,
///     so a host cannot quietly miss one and render a layout with no page state.
/// </summary>
public static class SampleServiceCollectionExtensions
{
    /// <summary>
    ///     Registers the per-circuit layout state and the sample source reader.
    /// </summary>
    /// <remarks>
    ///     <see cref="LayoutService" /> is scoped because it holds state that belongs to one visitor. Registering it as
    ///     a singleton would let one circuit's current page and theme show up in another's.
    /// </remarks>
    public static IServiceCollection AddGeoBlazorSamples(this IServiceCollection services)
    {
        services.AddScoped<LayoutService>();
        services.AddSingleton<ISampleSourceProvider, SampleSourceProvider>();

        return services;
    }
}
