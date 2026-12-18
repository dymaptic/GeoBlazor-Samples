using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;


namespace dymaptic.GeoBlazor.Sample.Shared.Shared;

public partial class NavMenu
{
    // Category name constants
    public static class Categories
    {
        public const string MapsAndScenes = "Maps & Scenes";
        public const string Layers = "Layers";
        public const string Visualization = "Visualization";
        public const string Widgets = "Widgets";
        public const string Queries = "Queries";
        public const string Interaction = "Interaction";
        public const string Location = "Location";
    }

    protected static readonly string[] GroupOrder =
        [Categories.MapsAndScenes, Categories.Layers, Categories.Visualization,
         Categories.Widgets, Categories.Queries, Categories.Interaction, Categories.Location];

    /// <summary>
    ///     The categorized pages of <see cref="AllPages" />, grouped in the menu's category order. Pages with no
    ///     category, such as the samples home, are pinned above the groups in the menu and are not included.
    /// </summary>
    public static IReadOnlyList<(string Category, PageLink[] Pages)> PagesByCategory => GroupOrder
        .Select(category => (Category: category, Pages: AllPages.Where(page => page.Category == category).ToArray()))
        .Where(group => group.Pages.Length > 0)
        .ToArray();

    [Inject]
    public required IJSRuntime JsRuntime { get; set; }
    [Inject]
    public required NavigationManager NavigationManager { get; set; }

    private string? NavMenuCssClass => CollapseNavMenu ? "lower-collapse" : null;
    private string? GlobalNavMenuCssClass => CollapseGlobalNavMenu ? "upper-collapse" : null;

    private IEnumerable<PageLink> FilteredPages => string.IsNullOrWhiteSpace(_searchText)
        ? Pages
        : Pages.Where(p => p.Title.Contains(_searchText, StringComparison.OrdinalIgnoreCase));

    protected IEnumerable<PageLink> UngroupedPages => FilteredPages.Where(p => p.Category is null);

    protected IEnumerable<(string GroupName, IEnumerable<PageLink> Pages)> GroupedFilteredPages =>
        GroupOrder
            .Select(g => (GroupName: g, Pages: FilteredPages.Where(p => p.Category == g)))
            .Where(g => g.Pages.Any());

    protected HashSet<string> ExpandedGroups { get; set; } = new();

    protected void ToggleGroup(string groupName)
    {
        if (!ExpandedGroups.Add(groupName))
        {
            ExpandedGroups.Remove(groupName);
        }
    }

    protected bool IsGroupExpanded(string groupName)
    {
        if (!string.IsNullOrWhiteSpace(_searchText))
            return true;

        return ExpandedGroups.Contains(groupName);
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        await base.OnAfterRenderAsync(firstRender);

        if (firstRender)
        {
            string currentPage = SampleRoutes
                .Slug(NavigationManager)
                .Replace("source-code/", "");

            if (currentPage != string.Empty)
            {
                string currentHref = SampleRoutes.Href(currentPage);
                string? group = Pages.FirstOrDefault(p => p.Href == currentHref)?.Category;

                if (group is not null)
                {
                    ExpandedGroups.Add(group);
                }

                await JsRuntime.InvokeVoidIfConnectedAsync("scrollToNav", currentPage);
            }

            StateHasChanged();
        }
    }

    protected void OnSearchFilter(string searchText)
    {
        _searchText = searchText;
        CollapseNavMenu = false;
    }

    protected void OnFullSearch(string searchText)
    {
        if (FilteredPages.Count() == 1)
        {
            CollapseNavMenu = true;
            NavigationManager.NavigateTo(FilteredPages.First().Href);
        }
    }

    protected void ToggleNavMenu()
    {
        CollapseNavMenu = !CollapseNavMenu;
    }

    protected void ToggleGlobalNavMenu()
    {
        CollapseGlobalNavMenu = !CollapseGlobalNavMenu;
    }

    protected async Task NavigateTo(string href)
    {
        if (href == SampleRoutes.Href(SampleRoutes.Slug(NavigationManager)))
        {
            // If the user clicks on the current page, we don't want to navigate away.
            return;
        }

        await JsRuntime.InvokeVoidIfConnectedAsync("setWaitCursor", true);

        await InvokeAsync(async () =>
        {
            NavigationManager.NavigateTo(href);
            await JsRuntime.InvokeVoidIfConnectedAsync("setWaitCursor", false);
            StateHasChanged();
        });
    }

    protected bool CollapseNavMenu { get; set; } = true;
    protected bool CollapseGlobalNavMenu { get; set; } = true;
    protected ElementReference? Navbar { get; set; }
    private string _searchText = string.Empty;

    public virtual PageLink[] Pages => AllPages;

    /// <summary>
    ///     Every page in the samples' navigation, in menu order. The menu and the samples home page both read this
    ///     list, so the home page's overview cannot drift from the menu.
    /// </summary>
    public static PageLink[] AllPages { get; } =
    [
        new(SampleRoutes.Href(""), "Home", "oi-home"),
        new(SampleRoutes.Href("navigation"), "Navigation", "oi-compass", Category: Categories.MapsAndScenes),
        new(SampleRoutes.Href("scene"), "Scene & Attributes", "oi-globe", Category: Categories.MapsAndScenes),
        new(SampleRoutes.Href("scene-root"), "Scene Root", "oi-globe", Category: Categories.MapsAndScenes),
        new(SampleRoutes.Href("basemaps"), "Basemaps", "oi-map", Category: Categories.MapsAndScenes),
        new(SampleRoutes.Href("web-map"), "Web Map", "oi-browser", Category: Categories.MapsAndScenes),
        new(SampleRoutes.Href("web-scene"), "Web Scene", "oi-box", Category: Categories.MapsAndScenes),
        new(SampleRoutes.Href("ground-elevation"), "Ground Elevation", "oi-layers", Category: Categories.MapsAndScenes),

        new(SampleRoutes.Href("feature-layers"), "Feature Layers", "oi-layers", Category: Categories.Layers),
        new(SampleRoutes.Href("map-image-layers"), "Map Image Layers", "oi-image", Category: Categories.Layers),
        new(SampleRoutes.Href("vector-layer"), "Vector Layer", "oi-arrow-right", Category: Categories.Layers),
        new(SampleRoutes.Href("csv-layer"), "CSV Layers", "oi-grid-four-up", Category: Categories.Layers),
        new(SampleRoutes.Href("kmllayers"), "KML Layers", "oi-excerpt", Category: Categories.Layers),
        new(SampleRoutes.Href("geojson-layers"), "GeoJSON Layers", null, "geojson.svg", Category: Categories.Layers),
        new(SampleRoutes.Href("georss-layer"), "GeoRSS Layer", "oi-rss", Category: Categories.Layers),
        new(SampleRoutes.Href("osm-layer"), "OpenStreetMaps Layer", null, "osm.webp", Category: Categories.Layers),
        new(SampleRoutes.Href("wcslayers"), "WCS Layers", "oi-project", Category: Categories.Layers),
        new(SampleRoutes.Href("wfslayers"), "WFS Layers", null, "wfs.svg", Category: Categories.Layers),
        new(SampleRoutes.Href("wmslayers"), "WMS Layers", null, "wms.svg", Category: Categories.Layers),
        new(SampleRoutes.Href("wmtslayers"), "WMTS Layers", null, "wmts.svg", Category: Categories.Layers),
        new(SampleRoutes.Href("imagerylayer"), "Imagery Layers", "oi-image", Category: Categories.Layers),
        new(SampleRoutes.Href("imagery-tile-layer"), "Imagery Tile Layers", null, "tile.webp",
            Category: Categories.Layers),
        new(SampleRoutes.Href("imagery-group-blend"), "Imagery Blend", null, "blend.svg", Category: Categories.Layers),
        new(SampleRoutes.Href("group-layers"), "Group Layers", null, "groupLayer.svg", Category: Categories.Layers),
        new(SampleRoutes.Href("ogc-feature-layers"), "OGC Feature Layers", "oi-layers", Category: Categories.Layers),
        new(SampleRoutes.Href("wfsutils"), "WFS Utils", "oi-wrench", Category: Categories.Layers),

        new(SampleRoutes.Href("labels"), "Labels", "oi-text", Category: Categories.Visualization),
        new(SampleRoutes.Href("unique-value"), "Unique Renderers", "oi-eyedropper", Category: Categories.Visualization),
        new(SampleRoutes.Href("marker-rotation"), "Marker Rotation", "oi-loop-circular",
            Category: Categories.Visualization),
        new(SampleRoutes.Href("clustering"), "Clustering", "oi-fullscreen-exit", Category: Categories.Visualization),
        new(SampleRoutes.Href("clustering-popups"), "Clustering Popups", "oi-fullscreen-enter",
            Category: Categories.Visualization),
        new(SampleRoutes.Href("cluster-pie-charts"), "Pie Chart Clusters", "oi-pie-chart",
            Category: Categories.Visualization),
        new(SampleRoutes.Href("slider-visualization"), "Slider Visualization", "oi-contrast",
            Category: Categories.Visualization),
        new(SampleRoutes.Href("binning"), "Binning", "oi-grid-three-up", Category: Categories.Visualization),
        new(SampleRoutes.Href("graphics-legend"), "Graphics Legend", "oi-list-rich",
            Category: Categories.Visualization),
        new(SampleRoutes.Href("geojson-styles"), "GeoJSON Styles", "oi-brush", Category: Categories.Visualization),
        new(SampleRoutes.Href("web-style-symbols"), "Web Style Symbols", "oi-brush",
            Category: Categories.Visualization),
        new(SampleRoutes.Href("cim-symbols"), "CIM Symbols", "oi-brush", Category: Categories.Visualization),

        new(SampleRoutes.Href("widgets"), "Widgets", "oi-location", Category: Categories.Widgets),
        new(SampleRoutes.Href("compass-widget"), "Compass Widget", "oi-compass", Category: Categories.Widgets),
        new(SampleRoutes.Href("scale-bar-widget"), "Scale Bar Widget", "oi-resize-width", Category: Categories.Widgets),
        new(SampleRoutes.Href("legends"), "Legend", null, "legend.svg", Category: Categories.Widgets),
        new(SampleRoutes.Href("popups"), "Popups", "oi-chat", Category: Categories.Widgets),
        new(SampleRoutes.Href("popup-actions"), "Popup Actions", "oi-bullhorn", Category: Categories.Widgets),
        new(SampleRoutes.Href("layer-lists"), "Layer Lists", "oi-list", Category: Categories.Widgets),
        new(SampleRoutes.Href("basemap-toggle-widget"), "Basemap Toggle", "oi-loop", Category: Categories.Widgets),
        new(SampleRoutes.Href("basemap-layer-lists"), "Basemap Layer Lists", "oi-spreadsheet",
            Category: Categories.Widgets),
        new(SampleRoutes.Href("locate-widget"), "Locate Widget", "oi-target", Category: Categories.Widgets),
        new(SampleRoutes.Href("measurement-widgets"), "Measurement Widgets", null, "ruler.svg",
            Category: Categories.Widgets),
        new(SampleRoutes.Href("search-multi-source"), "Search Multiple Sources", "oi-magnifying-glass",
            Category: Categories.Widgets),
        new(SampleRoutes.Href("bookmarks"), "Bookmarks", "oi-bookmark", Category: Categories.Widgets),
        new(SampleRoutes.Href("popup-edit"), "Popup Edit Data", "oi-pencil", Category: Categories.Widgets),
        new(SampleRoutes.Href("swipe"), "Swipe Widget", "oi-arrow-thick-left", Category: Categories.Widgets),
        new(SampleRoutes.Href("new-widgets"), "New Widgets", "oi-layers", Category: Categories.Widgets),
        new(SampleRoutes.Href("time-slider"), "Time Slider", "oi-vertical-align-center", Category: Categories.Widgets),
        new(SampleRoutes.Href("histogram-widget"), "Histogram Widget", "oi-bar-chart", Category: Categories.Widgets),
        new(SampleRoutes.Href("search-custom-source"), "Custom Search", "oi-magnifying-glass",
            Category: Categories.Widgets),
        new(SampleRoutes.Href("print-widget"), "Print Widgets", "oi-print", Category: Categories.Widgets),
        new(SampleRoutes.Href("custom-popup-content"), "Custom Popup Content", null, "customPopup.svg",
            Category: Categories.Widgets),
        new(SampleRoutes.Href("feature-tables"), "Feature Tables", null, "featureTable.svg",
            Category: Categories.Widgets),

        new(SampleRoutes.Href("sql-query"), "SQL Query", "oi-data-transfer-download", Category: Categories.Queries),
        new(SampleRoutes.Href("sql-filter-query"), "SQL Filter", "oi-arrow-thick-bottom", Category: Categories.Queries),
        new(SampleRoutes.Href("server-side-queries"), "Server-Side Queries", "oi-question-mark",
            Category: Categories.Queries),
        new(SampleRoutes.Href("query-related-features"), "Query Related Features", "oi-people",
            Category: Categories.Queries),
        new(SampleRoutes.Href("query-top-features"), "Query Top Features", "oi-arrow-thick-top",
            Category: Categories.Queries),
        new(SampleRoutes.Href("sketch-query"), "Sketch Query", "oi-location", Category: Categories.Queries),
        new(SampleRoutes.Href("spatial-relationships"), "Relationships", "oi-link-intact",
            Category: Categories.Queries),

        new(SampleRoutes.Href("drawing"), "Drawing", "oi-pencil", Category: Categories.Interaction),
        new(SampleRoutes.Href("click-to-add"), "Click to Add Point", "oi-map-marker", Category: Categories.Interaction),
        new(SampleRoutes.Href("many-graphics"), "Many Graphics", "oi-calculator", Category: Categories.Interaction),
        new(SampleRoutes.Href("events"), "Events", "oi-flash", Category: Categories.Interaction),
        new(SampleRoutes.Href("reactive-utils"), "Reactive Utils", "oi-wrench", Category: Categories.Interaction),
        new(SampleRoutes.Href("hit-tests"), "Hit Tests", "oi-star", Category: Categories.Interaction),
        new(SampleRoutes.Href("graphic-tracking"), "Graphic Tracking", "oi-move", Category: Categories.Interaction),
        new(SampleRoutes.Href("edit-feature-data"), "Edit Data", "oi-map-marker", Category: Categories.Interaction),
        new(SampleRoutes.Href("multi-feature-editing"), "Edit Several Features", "oi-layers",
            Category: Categories.Interaction),
        new(SampleRoutes.Href("update-feature-attributes"), "Update Attributes", "oi-brush",
            Category: Categories.Interaction),
        new(SampleRoutes.Href("apply-edits"), "Apply Edits", "oi-check", Category: Categories.Interaction),
        new(SampleRoutes.Href("sketch-as-editor"), "Sketch as Editor", null, "sketchEditor.svg",
            Category: Categories.Interaction),
        new(SampleRoutes.Href("trigger-update"), "Trigger Sketch Update", "oi-move",
            Category: Categories.Interaction),
        new(SampleRoutes.Href("highlight-features-by-geometry"), "Highlight by Geometry", "oi-target",
            Category: Categories.Interaction),

        new(SampleRoutes.Href("place-selector"), "Place Selector", "oi-arrow-bottom", Category: Categories.Location),
        new(SampleRoutes.Href("calculate-geometries"), "Calculate Geometries", "oi-clipboard",
            Category: Categories.Location),
        new(SampleRoutes.Href("projection"), "Display Projection", "oi-sun", Category: Categories.Location),
        new(SampleRoutes.Href("projection-tool"), "Projection Tool", "oi-cog", Category: Categories.Location),
        new(SampleRoutes.Href("basemap-projections"), "Basemap Projections", "oi-bullhorn",
            Category: Categories.Location),
        new(SampleRoutes.Href("geometry-methods"), "Geometry Methods", "oi-task", Category: Categories.Location),
        new(SampleRoutes.Href("locator-methods"), "Locator Methods", "oi-task", Category: Categories.Location),
        new(SampleRoutes.Href("reverse-geolocator"), "GeoLocator", "oi-arrow-circle-bottom",
            Category: Categories.Location),
        new(SampleRoutes.Href("service-areas"), "Service Areas", "oi-comment-square", Category: Categories.Location),
        new(SampleRoutes.Href("demographic-data"), "Demographics", "oi-people", Category: Categories.Location),
        new(SampleRoutes.Href("length-and-area"), "Length & Area", "oi-graph", Category: Categories.Location),
        new(SampleRoutes.Href("routes"), "Routes", "oi-transfer", Category: Categories.Location),
    ];

    public record PageLink(
        string Href, string Title, string? IconClass = null,
        string? ImageFile = null, string? Category = null);
}