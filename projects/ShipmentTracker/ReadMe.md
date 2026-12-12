> **GeoBlazor V5 update.** This project was originally written against dymaptic.GeoBlazor.Pro 4.2.0-beta-2.1 on net9.0 (through ShipmentTracker.Client). It now references the single `dymaptic.GeoBlazor` package (V5) and targets net11.0. If you are following a blog post written for the earlier version, the code here no longer matches it exactly.

# Shipment Tracker

Demo application to show how to visualize shipment
tracking information in GeoBlazor.

From the GeoBlazor-Samples repository root, run `git submodule update --init --recursive` before building ShipmentTracker. Its server and client projects reference the StateManagement library under `projects/dymaptic.Blazor.StateManagement`.

Sample data source: https://cobbl.io/

## Building

Two things have to be in place, and both are described here because a plain `dotnet build` fails with a bare NuGet error without them.

1. **The StateManagement checkout.** `projects/dymaptic.Blazor.StateManagement` is a Git submodule pinned to one revision of `dymaptic/dy-blazor-statemanagement`; the submodule is the sibling repository that `ShipmentTracker` needs, and an empty folder there fails the build at restore time.

   ```bash
   # from the repository root
   git submodule update --init --recursive
   ```

2. **The `dymaptic.GeoBlazor` V5 package.** `ShipmentTracker.Client` references the merged V5 package with `Version="5.*"`. Until V5 is published to nuget.org, restore stops with `NU1101: Unable to find package dymaptic.GeoBlazor`. Pack the library into the `geoblazor_local` feed that `nuget.config` already lists (the feed folder is gitignored):

   ```bash
   # from the GeoBlazor repository
   dotnet pack src/dymaptic.GeoBlazor/dymaptic.GeoBlazor.csproj -c Release -o ../GeoBlazor-Samples/geoblazor_local
   ```

   Unlike the apps under `samples/`, this project has no `UseProjectReferences` switch, so it always consumes the package and never the library source.

With both in place the build is the ordinary one:

```bash
cd projects/ShipmentTracker
dotnet build ShipmentTracker.csproj
```

The app runs on https://localhost:7139 and http://localhost:5141 from the launch profiles.
