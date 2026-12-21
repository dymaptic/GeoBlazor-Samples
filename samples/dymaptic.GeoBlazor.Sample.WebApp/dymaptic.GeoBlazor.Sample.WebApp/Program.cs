using dymaptic.GeoBlazor;
using dymaptic.GeoBlazor.Sample.Server;
using dymaptic.GeoBlazor.Sample.Shared.Shared;
using dymaptic.GeoBlazor.Sample.WebApp.Client;
using dymaptic.GeoBlazor.Sample.WebApp.Components;
using Microsoft.AspNetCore.Diagnostics;


WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddRazorComponents()
    .AddInteractiveWebAssemblyComponents()
    .AddInteractiveServerComponents();
builder.Services.AddHttpClient();

builder.Services.AddGeoBlazor(builder.Configuration);
builder.Services.AddGeoBlazorSamples(SampleSiteLinks.GeoBlazorOrigin);
builder.Services.AddSampleProxy();
builder.Configuration.AddInMemoryCollection();
builder.Services.AddMemoryCache();

WebApplication app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    // This host has no /Error page, and re-executing to a route that does not exist would send the failure through the
    // status-code pages and end on the samples' not-found page. Write the 500 here instead.
    app.UseExceptionHandler(errorApp => errorApp.Run(async context =>
    {
        context.Response.StatusCode = StatusCodes.Status500InternalServerError;
        await context.Response.WriteAsync("An unexpected error occurred.");
    }));

    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseStatusCodePagesWithReExecute("/samples/not-found", createScopeForStatusCodePages: true);

// Every sample page lives under /samples, so this redirect keeps a link written against the pre-prefix site working on
// this host, which is what lets the release-day bridge deploy it behind the same URLs the site will serve. It sits below
// UseHsts so an https response keeps its header, and it skips a request the pipeline re-executed internally, because a
// re-executed path is never a request for an old sample page.
app.Use(async (context, next) =>
{
    if (context.Features.Get<IExceptionHandlerFeature>() is not null
        || context.Features.Get<IStatusCodeReExecuteFeature>() is not null)
    {
        await next(context);
        return;
    }

    if (LegacySampleRoutes.Map(context.Request.Path) is { } target)
    {
        context.Response.Redirect($"{target}{context.Request.QueryString}");
        return;
    }

    await next(context);
});

app.UseHttpsRedirection();

// The rate limiter sits above the output cache so a cached proxy response still counts toward the per-client limit.
app.UseRateLimiter();
app.UseOutputCache();

app.UseStaticFiles();
app.MapStaticAssets();

app.UseAntiforgery();

app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode()
    .AddInteractiveWebAssemblyRenderMode()
    .AddAdditionalAssemblies(typeof(MainLayout).Assembly, typeof(Routes).Assembly);

app.MapSampleProxy();
app.Run();
