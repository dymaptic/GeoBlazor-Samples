> **GeoBlazor V5 update.** This project was originally written against dymaptic.GeoBlazor.Core 4.4.4. It now references the single `dymaptic.GeoBlazor` package (V5) and targets net11.0. If you are following a blog post written for the earlier version, the code here no longer matches it exactly.

# Iowa Bridges

A Blazor Web App (.NET 11) built with [GeoBlazor](https://geoblazor.com) Core 4.4.4 that visualizes Iowa bridge condition data from the FHWA National Bridge Inventory (NBI). Features condition-based symbology, sidebar filters (condition, year built, county), bridge popups, and a "Find Bridges at Risk" query workflow.

This sample was built end-to-end with Claude Code. The full story — including the prompt (see [`Claude.md`](./Claude.md)) and lessons learned about agentic GeoBlazor development — is on the GeoBlazor blog:

**[Building with Claude Code and GeoBlazor](https://geoblazor.com/blog/building-with-claude-code-and-geoblazor)**

## Run It

```bash
cd IowaBridges
dotnet run -lp https
```

Then browse to <https://localhost:7654>.

## Configuration

Add your ArcGIS API key and, optionally, a GeoBlazor registration key to `IowaBridges/appsettings.Development.json`:

```json
{
  "ArcGISApiKey": "YOUR_ARCGIS_API_KEY",
  "GeoBlazor": {
    "RegistrationKey": "YOUR_GEOBLAZOR_REGISTRATION_KEY"
  }
}
```

Get an ArcGIS API key at the [ArcGIS Location Platform](https://location.arcgis.com/) and, if you want one, a free GeoBlazor registration key at [geoblazor.com/keys](https://geoblazor.com/keys). GeoBlazor works without it.

## Data

- **Bridges:** [NTAD National Bridge Inventory](https://services.arcgis.com/xOi1kZaI0eWDREZv/ArcGIS/rest/services/NTAD_National_Bridge_Inventory/FeatureServer/0), filtered to Iowa (`STATE_CODE_001 = '19'`).
- **County boundaries:** [Iowa County Boundaries (Census)](https://services.arcgis.com/vPD5PVLI6sfkZ5E4/arcgis/rest/services/Iowa_County_Boundaries_Census/FeatureServer/0/).
