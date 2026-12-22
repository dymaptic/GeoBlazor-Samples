using dymaptic.GeoBlazor;
using dymaptic.GeoBlazor.Components.Logic;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using SpatialDispatch.Client.Services;
using SpatialDispatch.Shared.Api;
using SpatialDispatch.Shared.Demo;
using SpatialDispatch.Shared.Services;

WebAssemblyHostBuilder builder = WebAssemblyHostBuilder.CreateDefault(args);

builder.Services.AddScoped(_ => new HttpClient { BaseAddress = new Uri(builder.HostEnvironment.BaseAddress) });

// GeoBlazor 5 ships as a single package. A free registration key (or a legacy license key) silences the
// registration message, but no key never stops the application from running, so this always registers the
// same way. A missing ArcGIS API key is a separate concern, handled below by falling back to the
// straight-line route, so a key problem on the day costs the road route and nothing else.
builder.Services.AddGeoBlazor(builder.Configuration);

// The Task 3 swap, in full. The dispatch answer now comes from SQL Server spatial queries and the map's
// layers now come from the GeoJSON endpoints; not one component changed to make that true.
builder.Services.AddScoped<IDispatchService, ApiDispatchService>();
builder.Services.AddScoped<IMapLayerSource>(_ =>
    new ApiMapLayerSource(builder.HostEnvironment.BaseAddress));

// Routing is drawn after the database has already chosen the technician, so it never participates in the
// recommendation and its absence costs the demo nothing but a dashed line.
builder.Services.AddScoped<StraightLineRouteService>();

// GeoBlazor's documented convention is a top-level ArcGISApiKey, shared by the map and this route
// service. A nested ArcGis:ApiKey is still honored as a fallback for anyone who configured the app
// before this matched GeoBlazor.
string? arcGisApiKey = builder.Configuration["ArcGISApiKey"]
    ?? builder.Configuration["ArcGis:ApiKey"];

if (!string.IsNullOrWhiteSpace(arcGisApiKey))
{
    string routeUrl = builder.Configuration["ArcGis:RouteUrl"] ?? ArcGisRouteService.DefaultRouteUrl;

    builder.Services.AddScoped<IRouteService>(services => new ArcGisRouteService(
        services.GetRequiredService<RouteService>(),
        services.GetRequiredService<StraightLineRouteService>(),
        services.GetRequiredService<ILogger<ArcGisRouteService>>(),
        arcGisApiKey,
        routeUrl));
}
else
{
    builder.Services.AddScoped<IRouteService>(
        services => services.GetRequiredService<StraightLineRouteService>());
}

await builder.Build().RunAsync();
