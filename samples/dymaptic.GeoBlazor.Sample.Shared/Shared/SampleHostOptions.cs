namespace dymaptic.GeoBlazor.Sample.Shared.Shared;

/// <summary>
///     How the host around the samples shapes their layout.
/// </summary>
/// <param name="HostRendersSiteHeader">
///     True when the host renders its own site header above the samples, as GeoBlazor.com does. The samples' nav then
///     leaves out its own top menu and keeps only the samples list. The samples' own hosts leave this false.
/// </param>
public sealed record SampleHostOptions(bool HostRendersSiteHeader = false);
