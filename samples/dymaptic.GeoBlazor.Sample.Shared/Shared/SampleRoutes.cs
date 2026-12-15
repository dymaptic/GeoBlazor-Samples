using Microsoft.AspNetCore.Components;


namespace dymaptic.GeoBlazor.Sample.Shared.Shared;

/// <summary>
///     The one place the samples' route prefix lives. Every <c>@page</c> directive spells the prefix out in full, so it
///     can be read in the source viewer and found with a search; this type serves the code that builds a URL or
///     compares against the current location, where a bare slug would resolve against the host root and silently miss
///     the prefix.
/// </summary>
/// <remarks>
///     The samples are served from <c>/samples</c> both by their own hosts and by geoblazor.com, so a link built here
///     works on either without the host telling it where it is mounted.
/// </remarks>
public static class SampleRoutes
{
    /// <summary>
    ///     The path segment every sample page sits under.
    /// </summary>
    public const string Prefix = "/samples";

    /// <summary>
    ///     The application-absolute path for a slug such as <c>navigation</c>. An empty slug resolves to the samples
    ///     home, and a slug that already carries the prefix resolves to itself rather than to
    ///     <c>/samples/samples/...</c>.
    /// </summary>
    public static string Href(string? slug)
    {
        string segment = Prefix.Trim('/');
        string trimmed = (slug ?? string.Empty).Trim().Trim('/');

        if (trimmed.Length == 0) return Prefix;

        if (trimmed.Equals(segment, StringComparison.OrdinalIgnoreCase)) return Prefix;

        if (trimmed.StartsWith($"{segment}/", StringComparison.OrdinalIgnoreCase))
        {
            return $"{Prefix}/{trimmed[(segment.Length + 1)..]}";
        }

        return $"{Prefix}/{trimmed}";
    }

    /// <summary>
    ///     The slug of the page currently shown, with the prefix, query, and fragment removed.
    /// </summary>
    /// <remarks>
    ///     The base-relative path is what keeps a host mounted under a path base from leaving that segment ahead of the
    ///     prefix. Every host serves at the root today, and this costs nothing.
    /// </remarks>
    public static string Slug(NavigationManager navigationManager)
    {
        return Slug(navigationManager.ToBaseRelativePath(navigationManager.Uri));
    }

    /// <summary>
    ///     The slug of the page at <paramref name="uri" />, which may be absolute or base-relative.
    /// </summary>
    public static string Slug(string? uri)
    {
        if (string.IsNullOrEmpty(uri)) return string.Empty;

        string segment = Prefix.Trim('/');
        string path = uri;

        int queryOrFragment = path.IndexOfAny(['?', '#']);

        if (queryOrFragment >= 0)
        {
            path = path[..queryOrFragment];
        }

        // An absolute URI carries a scheme and authority ahead of its path.
        int scheme = path.IndexOf("://", StringComparison.Ordinal);

        if (scheme >= 0)
        {
            int pathStart = path.IndexOf('/', scheme + 3);
            path = pathStart < 0 ? string.Empty : path[pathStart..];
        }

        path = path.Trim('/');

        if (path.Equals(segment, StringComparison.OrdinalIgnoreCase)) return string.Empty;

        if (path.StartsWith($"{segment}/", StringComparison.OrdinalIgnoreCase))
        {
            path = path[(segment.Length + 1)..];
        }

        return path;
    }
}
