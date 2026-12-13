# NationFinder

> **GeoBlazor V5 update.** This project was originally written against dymaptic.GeoBlazor.Pro 4.2.0-beta-2.1 on net9.0. It now references the single `dymaptic.GeoBlazor` package (V5) and targets net11.0. If you are following a blog post written for the earlier version, the code here no longer matches it exactly.

## Build & Run

NationFinder builds with the .NET 11 SDK alone. It needs no workload beyond the SDK, and in particular not `wasm-tools`:

```bash
cd projects/NationFinder
dotnet build NationFinder/NationFinder.csproj
dotnet run --project NationFinder/NationFinder.csproj
```

The client runs WebAssembly with SIMD at the .NET default, so the browser needs WebAssembly SIMD support, which every current evergreen browser has.

## Configuration

The landing page is `@rendermode InteractiveAuto`, so it runs in two places and each reads its own configuration. Set the key in both unless you only need to look at the first load.

| Lane | Where `ArcGISApiKey` goes |
|---|---|
| Server, the first render, and the render server | `NationFinder/appsettings.Development.json`, user secrets (`dotnet user-secrets set "ArcGISApiKey" "..." --project NationFinder`), or an environment variable |
| WebAssembly, once the client bundle takes over | `NationFinder.Client/wwwroot/appsettings.json` |

Without a key the World Imagery basemap fails to load with `Invalid token` and the map draws no tiles.
