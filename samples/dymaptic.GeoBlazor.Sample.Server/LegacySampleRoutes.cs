using dymaptic.GeoBlazor.Sample.Shared.Shared;
using Microsoft.AspNetCore.Http;


namespace dymaptic.GeoBlazor.Sample.Server;

/// <summary>
///     The single table of sample paths from before the <c>/samples</c> prefix, and where each one lives now.
/// </summary>
/// <remarks>
///     Two callers use it: the samples' own host, so a bookmarked URL keeps working after the prefix lands, and
///     geoblazor.com, which redirects the retired <c>samples.geoblazor.com</c> host through the same mapping. Keeping
///     one table means the two cannot disagree about where a page went.
///     <para>
///         The fallback below moves any extension-less path, so mount this only on a host that serves nothing but
///         samples, or on the retired samples host where every path was a sample path. On a host that also serves its
///         own pages, an extension-less path of its own would be sent under the prefix.
///     </para>
/// </remarks>
public static class LegacySampleRoutes
{
    /// <summary>
    ///     Where a path from the pre-prefix samples site lives now, or <see langword="null" /> when the path is not a
    ///     sample page and must be left alone.
    /// </summary>
    /// <param name="path">The request path, as the pipeline received it.</param>
    /// <remarks>
    ///     A path is a sample page when its last segment carries no file extension, the same rule the Blazor router's
    ///     <c>nonfile</c> constraint applies, and when it is not one of the paths the framework owns
    ///     (<c>/_framework</c>, <c>/_content</c>, <c>/_blazor</c>) or a path already under the prefix. Everything else
    ///     is a host asset or a circuit request, which must never be redirected.
    /// </remarks>
    public static PathString? Map(PathString path)
    {
        string value = path.Value ?? string.Empty;
        string trimmed = value.TrimEnd('/');

        if (trimmed.Length == 0) return SampleRoutes.Prefix;

        string lower = trimmed.ToLowerInvariant();

        if (IsUnderPrefix(lower) || IsFrameworkOwned(lower)) return null;

        if (!IsPageLike(lower)) return null;

        return retiredRoutes.TryGetValue(lower, out string? target) ? target : SampleRoutes.Prefix + trimmed;
    }

    private static bool IsUnderPrefix(string lowerPath)
    {
        string prefix = SampleRoutes.Prefix.ToLowerInvariant();

        return lowerPath.Equals(prefix, StringComparison.Ordinal)
            || lowerPath.StartsWith($"{prefix}/", StringComparison.Ordinal);
    }

    private static bool IsFrameworkOwned(string lowerPath)
    {
        foreach (string owned in FrameworkOwnedPrefixes)
        {
            if (lowerPath.Equals(owned, StringComparison.Ordinal)
                || lowerPath.StartsWith($"{owned}/", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsPageLike(string lowerPath)
    {
        // The old /living-atlas/{mapType}/{portalIdOrUrl} route accepted a portal URL as its last segment, and a URL
        // carries dots. That shape is page-like whatever its last segment looks like.
        if (lowerPath.StartsWith($"{LivingAtlasPrefix}/", StringComparison.Ordinal)) return true;

        int lastSlash = lowerPath.LastIndexOf('/');
        string lastSegment = lastSlash < 0 ? lowerPath : lowerPath[(lastSlash + 1)..];

        return !lastSegment.Contains('.');
    }

    private const string LivingAtlasPrefix = "/living-atlas";

    private static readonly string[] FrameworkOwnedPrefixes = ["/_framework", "/_content", "/_blazor"];

    /// <summary>
    ///     Paths whose page was renamed, dropped, or split up before the prefix landed. A retired page points at the
    ///     sample that replaced it rather than at a 404, because the old URL is in search results and in blog posts.
    /// </summary>
    private static readonly Dictionary<string, string> retiredRoutes = new(StringComparer.Ordinal)
    {
        ["/pro-widgets"] = $"{SampleRoutes.Prefix}/widgets",
        ["/pro-bookmarks"] = $"{SampleRoutes.Prefix}/bookmarks",
        ["/web-style-symbols-3d"] = $"{SampleRoutes.Prefix}/web-style-symbols",
        ["/editor"] = $"{SampleRoutes.Prefix}/edit-feature-data",
        ["/token-refresh"] = SampleRoutes.Prefix
    };
}
