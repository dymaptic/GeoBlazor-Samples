# NationFinder

> **GeoBlazor V5 update.** This project was originally written against dymaptic.GeoBlazor.Pro 4.2.0-beta-2.1 on net9.0. It now references the single `dymaptic.GeoBlazor` package (V5) and targets net11.0. If you are following a blog post written for the earlier version, the code here no longer matches it exactly.

## Build & Run

NationFinder builds with the .NET 11 SDK alone. It needs no workload beyond the SDK, and in particular not `wasm-tools`:

```bash
cd projects/NationFinder
dotnet build NationFinder/NationFinder.csproj
dotnet run --project NationFinder/NationFinder.csproj
```

The client runs WebAssembly with SIMD at the .NET default, so the browser needs WebAssembly SIMD support, which every current evergreen browser has. `NationFinder.Client.csproj` used to set `WasmEnableSIMD` to `false`, and that setting forced a native relink of the runtime, which is what made the `wasm-tools` workload a build requirement.

Set an ArcGIS API key before running the app: as `ArcGISApiKey` in `NationFinder/appsettings.Development.json`, in user secrets (`dotnet user-secrets set "ArcGISApiKey" "..." --project NationFinder`), or in an environment variable of the same name. Without a key the World Imagery basemap fails to load with `Invalid token` and the map draws no tiles.
