using System.Diagnostics;
using System.Net;
using System.Text.RegularExpressions;
using dymaptic.GeoBlazor.Sample.Shared.CodeHighlighting;

namespace dymaptic.GeoBlazor.Sample.Shared.Tests;

/// <summary>
///     The Razor highlighter has to color Razor syntax without losing or shifting source text. The
///     nested C# parser once applied an embedded block's offset more than once, which corrupted
///     tokens after the first multi-capture match, so these tests assert both classes and text.
/// </summary>
[TestClass]
public class CodeHighlightingTests
{
    [TestMethod]
    public void RazorDirectivesAreColoredAndUnchanged()
    {
        const string code = "@page \"/samples/scene-root\"\n@inherits SamplePage";

        string html = CodeHighlighter.Highlight(code, "razor");

        Assert.Contains("<span class=\"tok-razor\">@page</span>", html);
        Assert.Contains("<span class=\"tok-string\">&quot;/samples/scene-root&quot;</span>", html);
        Assert.Contains("<span class=\"tok-razor\">@inherits</span>", html);
        Assert.Contains("<span class=\"tok-type\">SamplePage</span>", html);
        AssertUnchanged(code, html);
    }

    [TestMethod]
    public void RazorCodeBlockUsesCSharpRulesAndStaysIntact()
    {
        const string code = """
                            @code {
                                private void M() { new Graphic(_point, new MapColor("orange")); }
                            }
                            """;

        string html = CodeHighlighter.Highlight(code, "razor");

        Assert.Contains("<span class=\"tok-razor\">@code</span>", html);
        Assert.Contains("<span class=\"tok-keyword\">private</span>", html);
        Assert.Contains("<span class=\"tok-keyword\">void</span>", html);
        Assert.Contains("<span class=\"tok-method\">M</span>", html);
        Assert.Contains("<span class=\"tok-keyword\">new</span>", html);
        Assert.Contains("<span class=\"tok-type\">Graphic</span>", html);
        Assert.Contains("<span class=\"tok-variable\">_point</span>", html);
        Assert.Contains("<span class=\"tok-type\">MapColor</span>", html);
        Assert.Contains("<span class=\"tok-string\">&quot;orange&quot;</span>", html);
        Assert.DoesNotContain("tok-keyword\">rap</span>", html);
        AssertUnchanged(code, html);
    }

    [TestMethod]
    public void RazorComponentTagsAndAttributesAreColored()
    {
        const string code = """
                            <FeatureLayer @ref="_layer" Url="https://example.com" />
                            <dymaptic.GeoBlazor.Components.Scene @ref="_scene" Class="map-view" />
                            """;

        string html = CodeHighlighter.Highlight(code, "razor");

        Assert.Contains("<span class=\"tok-tag\">FeatureLayer</span>", html);
        Assert.Contains("<span class=\"tok-razor\">@ref</span>", html);
        Assert.Contains("<span class=\"tok-attribute\">Url</span>", html);
        Assert.Contains("<span class=\"tok-string\">&quot;https://example.com&quot;</span>", html);
        Assert.Contains("<span class=\"tok-tag\">dymaptic.GeoBlazor.Components.Scene</span>", html);
        Assert.Contains("<span class=\"tok-attribute\">Class</span>", html);
        AssertUnchanged(code, html);
    }

    [TestMethod]
    public void RazorFullyQualifiedOpeningTagIsColored()
    {
        const string code = """
                            <dymaptic.GeoBlazor.Components.Scene @ref="_scene" Class="map-view">
                            </dymaptic.GeoBlazor.Components.Scene>
                            """;

        string html = CodeHighlighter.Highlight(code, "razor");

        Assert.Contains("<span class=\"tok-delimiter\">&lt;</span><span class=\"tok-tag\">dymaptic.GeoBlazor.Components.Scene</span>", html);
        Assert.Contains("<span class=\"tok-razor\">@ref</span>", html);
        Assert.Contains("<span class=\"tok-attribute\">Class</span>", html);
        Assert.Contains("<span class=\"tok-string\">&quot;map-view&quot;</span>", html);
        Assert.Contains("<span class=\"tok-delimiter\">&lt;/</span><span class=\"tok-tag\">dymaptic.GeoBlazor.Components.Scene</span>", html);
        AssertUnchanged(code, html);
    }

    [TestMethod]
    public void RazorMultilineTagAttributesAreColored()
    {
        const string code = """
                            <FeatureLayer @ref="_layer"
                                          Url="https://example.com"
                                          Visible="true">
                            </FeatureLayer>
                            """;

        string html = CodeHighlighter.Highlight(code, "razor");

        Assert.Contains("<span class=\"tok-tag\">FeatureLayer</span>", html);
        Assert.Contains("<span class=\"tok-razor\">@ref</span>", html);
        Assert.Contains("<span class=\"tok-attribute\">Url</span>", html);
        Assert.Contains("<span class=\"tok-string\">&quot;https://example.com&quot;</span>", html);
        Assert.Contains("<span class=\"tok-attribute\">Visible</span>", html);
        Assert.Contains("<span class=\"tok-string\">&quot;true&quot;</span>", html);
        AssertUnchanged(code, html);
    }

    [TestMethod]
    public void RazorMultilineTagWithNestedQuotesStaysColored()
    {
        const string code = """
                            <dymaptic.GeoBlazor.Components.Scene @ref="_scene" Class="map-view"
                                                                 Longitude="-118.805" Latitude="33.95" ZIndex="2000" Tilt="76"
                                                                 QualityProfile="SceneQualityProfile.High"
                                                                 Ground="@("world-elevation")"
                                                                 OnViewRendered="OnViewRendered">
                            </dymaptic.GeoBlazor.Components.Scene>
                            """;

        string html = CodeHighlighter.Highlight(code, "razor");

        Assert.Contains("<span class=\"tok-tag\">dymaptic.GeoBlazor.Components.Scene</span>", html);
        Assert.Contains("<span class=\"tok-attribute\">Longitude</span>", html);
        Assert.Contains("<span class=\"tok-attribute\">QualityProfile</span>", html);
        Assert.Contains("<span class=\"tok-attribute\">Ground</span>", html);
        Assert.Contains("<span class=\"tok-string\">&quot;@(&quot;world-elevation&quot;)&quot;</span>", html);
        Assert.Contains("<span class=\"tok-attribute\">OnViewRendered</span>", html);
        AssertUnchanged(code, html);
    }

    [TestMethod]
    public void RazorHtmlTagsAndAttributeNamesAreColored()
    {
        const string code = """
                            <h1>Scene Root</h1>
                            <div class="spaced-row">
                                <button disabled="@(!_rendered)" @onclick="FlyToPoint">Center</button>
                            </div>
                            <p class="instructions">A <code>Scene</code> renders</p>
                            """;

        string html = CodeHighlighter.Highlight(code, "razor");

        Assert.Contains("<span class=\"tok-delimiter\">&lt;</span><span class=\"tok-tag\">h1</span><span class=\"tok-delimiter\">&gt;</span>", html);
        Assert.Contains("<span class=\"tok-delimiter\">&lt;</span><span class=\"tok-tag\">div</span> <span class=\"tok-attribute\">class</span>", html);
        Assert.Contains("<span class=\"tok-delimiter\">&lt;</span><span class=\"tok-tag\">button</span> <span class=\"tok-attribute\">disabled</span>", html);
        Assert.Contains("<span class=\"tok-delimiter\">&lt;</span><span class=\"tok-tag\">p</span> <span class=\"tok-attribute\">class</span>", html);
        Assert.Contains("<span class=\"tok-delimiter\">&lt;</span><span class=\"tok-tag\">code</span><span class=\"tok-delimiter\">&gt;</span>", html);
        Assert.Contains("<span class=\"tok-delimiter\">&lt;/</span><span class=\"tok-tag\">h1</span><span class=\"tok-delimiter\">&gt;</span>", html);
        Assert.Contains("<span class=\"tok-razor\">@onclick</span>", html);
        AssertUnchanged(code, html);
    }

    [TestMethod]
    public void RazorQuotedExpressionDoesNotConsumeLaterParentheses()
    {
        const string code = """<a title="@(x)">(y)</a>""";

        string html = CodeHighlighter.Highlight(code, "razor");

        Assert.Contains("<span class=\"tok-attribute\">title</span><span class=\"tok-delimiter\">=</span><span class=\"tok-string\">&quot;@(x)&quot;</span><span class=\"tok-delimiter\">&gt;</span>(y)<span class=\"tok-delimiter\">&lt;/</span><span class=\"tok-tag\">a</span><span class=\"tok-delimiter\">&gt;</span>", html);
        AssertUnchanged(code, html);
    }

    [TestMethod]
    public void RazorUnterminatedTagWithRepeatedExpressionsStaysFast()
    {
        const int expressionCount = 25;
        string attributes = string.Join(' ', Enumerable.Range(0, expressionCount)
            .Select(i => $"Attr{i}=\"@(value{i})\""));
        string code = $"<FeatureLayer {attributes}";

        Stopwatch stopwatch = Stopwatch.StartNew();
        string html = CodeHighlighter.Highlight(code, "razor");
        stopwatch.Stop();

        Assert.IsTrue(stopwatch.Elapsed < TimeSpan.FromSeconds(5),
            $"Highlighting an unterminated tag took {stopwatch.Elapsed.TotalSeconds:0.00} seconds.");
        AssertUnchanged(code, html);
    }

    private static void AssertUnchanged(string code, string html)
    {
        int start = html.IndexOf("<pre>", StringComparison.Ordinal) + "<pre>".Length;
        int end = html.LastIndexOf("</pre>", StringComparison.Ordinal);
        string withoutTags = Regex.Replace(html[start..end], "<[^>]+>", string.Empty);

        Assert.AreEqual(code.Trim(), WebUtility.HtmlDecode(withoutTags).Trim());
    }
}
