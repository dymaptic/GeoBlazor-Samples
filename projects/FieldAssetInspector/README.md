> **GeoBlazor V5 update.** This project was originally written against dymaptic.GeoBlazor.Core with a floating version (the latest at the time). It now references the single `dymaptic.GeoBlazor` package (V5) and targets net10.0. If you are following a blog post written for the earlier version, the code here no longer matches it exactly.

# Field Asset Inspector

A cross-platform **Uno Platform** application demonstrating **GeoBlazor** map integration via MAUI Embedding.

[Read the blog post](https://geoblazor.com/blog/bridging-multiple-platforms-with-geoblazor-and-uno)

![Screenshot](Screenshot.png)

## Overview

This sample showcases how to embed GeoBlazor mapping capabilities inside an Uno Platform app using the MAUI Embedding feature. Users can interact with an ArcGIS map to view and inspect attributes of railroad bridge assets.

### Architecture

The solution consists of three projects:

| Project | Purpose |
|---------|---------|
| **FieldAssetInspector** | Uno Platform host app — provides the native XAML shell with sidebar and asset detail panel |
| **FieldAssetInspector.MauiControls** | .NET MAUI class library — wraps a `BlazorWebView` in a `ContentView` for embedding in Uno via `MauiHost` |
| **FieldAssetInspector.Razor** | Razor Class Library — contains the GeoBlazor map component, feature layer configuration, and hit-test interaction logic |

```
┌─────────────────────────────────────────────────────┐
│  Uno Platform App (XAML)                            │
│  ┌──────────┐  ┌────────────────────────────────┐   │
│  │ Sidebar  │  │  MauiHost                      │   │
│  │ (XAML)   │  │  ┌──────────────────────────┐  │   │
│  │          │  │  │ BlazorWebView            │  │   │
│  │ - Asset  │  │  │  ┌────────────────────┐  │  │   │
│  │   ID     │  │  │  │ GeoBlazor Map      │  │  │   │
│  │ - Type   │  │  │  │ + Feature Layer    │  │  │   │
│  │ - Attrs  │  │  │  │ + Widgets          │  │  │   │
│  │ - Notes  │  │  │  └────────────────────┘  │  │   │
│  │          │  │  └──────────────────────────┘  │   │
│  │ [Save]   │  └────────────────────────────────┘   │
│  └──────────┘                                       │
└─────────────────────────────────────────────────────┘
```

### Supported Platforms

Via Uno Platform + MAUI Embedding:

- **Windows** (WinAppSDK)
- **Android**
- **iOS**
- **macOS** (Mac Catalyst)

> **Note:** The WebAssembly (`browserwasm`) target is not included because MAUI Embedding (and thus `BlazorWebView`) is not supported on Uno's WASM target. For a web-hosted GeoBlazor experience, see the other sample projects in this repository.

## Prerequisites

- .NET 10.0 SDK
- The MAUI workloads for each target platform you build: `maui-ios`, `maui-maccatalyst`, and `maui-android` (the .NET MAUI packs for the iOS, macOS, and Android targets), installed with `dotnet workload install maui-ios maui-maccatalyst maui-android` (on Windows, add `maui-windows` for the WinAppSDK target). Without them the build stops at restore with `NETSDK1147`, naming the workload it wants, for example `the following workloads must be installed: maui-ios`.
- Xcode with an iOS SDK for the iOS and Mac Catalyst targets, and the Android SDK for the Android target.
- Uno Platform SDK (`Uno.Sdk 6.5.31` — defined in `global.json`)
- An **ArcGIS API key** ([get one free](https://developers.arcgis.com/sign-up/))
- Optionally, a free **GeoBlazor registration key** ([geoblazor.com/keys](https://geoblazor.com/keys)); GeoBlazor works without one

> **Not built in CI.** FieldAssetInspector is a standalone solution, `FieldAssetInspector.sln`, that is deliberately left out of the repository's `samples.slnx` and out of both GitHub workflows. Two of its target frameworks, iOS and Mac Catalyst, need the MAUI workloads plus Xcode, so no Linux runner can build the project as a whole. Build it locally, as below, rather than expecting the sample build to cover it.

> **Target framework.** This is the one sample still on `net10.0` while the rest of the repository targets `net11.0`. The pinned `Uno.Sdk` decides which target frameworks are legal, and no Uno Platform release before `Uno.Sdk 7.0` accepts a `net11.0` target. Uno 7 also renames the `MauiEmbedding` feature to `MauiNativeEmbedding` and changes which embedding packages it selects, so the move needs that migration worked through on a machine with the MAUI and Uno workloads before the target frameworks can be raised.

> **Package.** `FieldAssetInspector.Razor` references the merged `dymaptic.GeoBlazor` V5 package with a floating version. Until that package reaches nuget.org, pack it into the repository's `geoblazor_local` feed first (the command is in the repository README); otherwise restore reports `NU1101: Unable to find package dymaptic.GeoBlazor`.

## Configuration

Set your API keys in `FieldAssetInspector/appsettings.json`:

```json
{
  "ArcGISApiKey": "YOUR_ARCGIS_API_KEY"
}
```

Or use .NET user secrets for local development.

## Build & Run

Install the MAUI workloads once per machine, then build the target you want:

```bash
dotnet workload install maui-ios maui-maccatalyst maui-android

cd projects/FieldAssetInspector

# Windows (WinAppSDK)
dotnet build FieldAssetInspector/FieldAssetInspector.csproj -f net10.0-windows10.0.26100

# Android
dotnet build FieldAssetInspector/FieldAssetInspector.csproj -f net10.0-android

# iOS
dotnet build FieldAssetInspector/FieldAssetInspector.csproj -f net10.0-ios
```

## Features Demonstrated

- **Uno Platform XAML** — Native sidebar with `TextBlock`, `TextBox`, and `Button` controls using Material theme
- **MAUI Embedding** — `MauiHost` control embedding a `BlazorWebView` inside Uno XAML
- **GeoBlazor** — `MapView` with `FeatureLayer`, `PictureMarkerSymbol` renderer, and interactive hit-testing
- **Cross-boundary communication** — Singleton `AssetSelectionService` bridges events from Blazor to native XAML
- **Cross-platform** — Single codebase targeting 4 platforms via Uno Platform

## Data Source

The sample uses Esri's public [Railroad Bridges](https://www.arcgis.com/home/item.html?id=c553cf96679d4454b1d60aa0b6a268f9) portal item, displaying bridge locations as point features with a custom `PictureMarkerSymbol`.
