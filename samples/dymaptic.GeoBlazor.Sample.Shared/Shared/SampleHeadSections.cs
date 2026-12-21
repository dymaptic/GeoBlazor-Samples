namespace dymaptic.GeoBlazor.Sample.Shared.Shared;

/// <summary>
///     Names of the component sections the samples publish outside Blazor's standard head section.
/// </summary>
/// <remarks>
///     <c>HeadContent</c> registers a section provider under one shared head section, and the last provider wins.
///     Map views render GeoBlazor's <c>HeadTags</c>, whose <c>HeadContent</c> would therefore replace the layout's
///     metadata instead of adding to it. The layout publishes its description, Open Graph, and Twitter tags through
///     this section so the map's preload links and the page metadata both reach the document head.
/// </remarks>
public static class SampleHeadSections
{
    /// <summary>
    ///     The section carrying the layout's description, Open Graph, and Twitter card metadata.
    /// </summary>
    public const string Metadata = "samples-metadata";
}
