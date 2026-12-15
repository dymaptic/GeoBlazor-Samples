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

    private static void AssertUnchanged(string code, string html)
    {
        int start = html.IndexOf("<pre>", StringComparison.Ordinal) + "<pre>".Length;
        int end = html.LastIndexOf("</pre>", StringComparison.Ordinal);
        string withoutTags = Regex.Replace(html[start..end], "<[^>]+>", string.Empty);

        Assert.AreEqual(code.Trim(), WebUtility.HtmlDecode(withoutTags).Trim());
    }
}
