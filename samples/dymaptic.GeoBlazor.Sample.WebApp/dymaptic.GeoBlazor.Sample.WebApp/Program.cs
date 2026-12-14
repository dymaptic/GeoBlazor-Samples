using dymaptic.GeoBlazor;
using dymaptic.GeoBlazor.Sample.Server;
using dymaptic.GeoBlazor.Sample.Shared.Shared;
using dymaptic.GeoBlazor.Sample.WebApp.Client;
using dymaptic.GeoBlazor.Sample.WebApp.Components;


WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddRazorComponents()
    .AddInteractiveWebAssemblyComponents()
    .AddInteractiveServerComponents();
builder.Services.AddHttpClient();

builder.Services.AddGeoBlazor(builder.Configuration);
builder.Services.AddGeoBlazorSamples();
builder.Services.AddSampleProxy();
builder.Configuration.AddInMemoryCollection();
builder.Services.AddMemoryCache();

WebApplication app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);

    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseStatusCodePagesWithReExecute("/samples/not-found", createScopeForStatusCodePages: true);

// Every sample page lives under /samples, so this redirect keeps a link written against the pre-prefix site working on
// this host. It is what lets the release-day bridge deploy this host behind the same URLs the site will serve.
app.Use(async (context, next) =>
{
    if (LegacySampleRoutes.Map(context.Request.Path) is { } target)
    {
        context.Response.Redirect($"{target}{context.Request.QueryString}");
        return;
    }

    await next(context);
});

app.UseHttpsRedirection();
app.UseOutputCache();
app.UseRateLimiter();

app.UseStaticFiles();
app.MapStaticAssets();

app.UseAntiforgery();

app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode()
    .AddInteractiveWebAssemblyRenderMode()
    .AddAdditionalAssemblies(typeof(MainLayout).Assembly, typeof(Routes).Assembly);

app.MapSampleProxy();
app.Run();
