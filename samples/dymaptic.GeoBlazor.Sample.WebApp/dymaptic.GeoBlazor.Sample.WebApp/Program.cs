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

// Registered first, so the exception handler's and the status-code pages' internal re-execution never runs through it:
// a re-executed path such as /Error or /samples/not-found is not a request for an old sample page.
app.Use(async (context, next) =>
{
    if (LegacySampleRoutes.Map(context.Request.Path) is { } target)
    {
        context.Response.Redirect($"{target}{context.Request.QueryString}");
        return;
    }

    await next(context);
});

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);

    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseStatusCodePagesWithReExecute("/samples/not-found", createScopeForStatusCodePages: true);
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
