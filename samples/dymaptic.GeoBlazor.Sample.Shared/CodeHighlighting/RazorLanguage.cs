using ColorCode;
using ColorCode.Common;
using static dymaptic.GeoBlazor.Sample.Shared.CodeHighlighting.CSharpLanguage;

namespace dymaptic.GeoBlazor.Sample.Shared.CodeHighlighting;

/// <summary>
/// Razor markup with embedded C#. The site used ColorCode's ASP.NET Web Forms language before,
/// whose tag pattern rejects attribute names that start with "@", so a tag such as
/// <c>&lt;FeatureLayer @ref="..."&gt;</c> was left uncolored.
/// </summary>
/// <remarks>
/// A capture named <c>&amp;gb-csharp</c> hands that span to <see cref="CSharpLanguage"/>. An
/// <c>@code</c> block runs to the end of the sample, because matching its braces would need
/// .NET balancing groups, and ColorCode renumbers groups when it joins rules into one regex.
/// </remarks>
public sealed class RazorLanguage : ILanguage
{
    public const string LanguageId = "gb-razor";

    public string Id => LanguageId;
    public string Name => "Razor";
    public string CssClassName => "razor";
    public string FirstLinePattern => null!;
    public IList<LanguageRule> Rules { get; } = BuildRules();

    // Most "html" samples on the site are Razor markup, and plain HTML is a subset of it.
    public bool HasAlias(string lang) => lang is "razor" or "cshtml" or "html";

    private static List<LanguageRule> BuildRules() =>
    [
        Rule(@"(?s)@\*.*?\*@", (0, ScopeName.Comment)),
        Rule(@"(?s)<!--.*?-->", (0, ScopeName.HtmlComment)),
        Rule(@"(?i)(<!)(DOCTYPE)([^>]*)(>)",
            (1, ScopeName.HtmlTagDelimiter), (2, ScopeName.HtmlElementName),
            (3, ScopeName.HtmlAttributeName), (4, ScopeName.HtmlTagDelimiter)),
        Rule(@"(?s)(@(?:code|functions))\b(.*)", (1, CodeScopes.RazorTransition), (2, EmbeddedCSharp)),
        Rule(@"^([ \t]*@(?:page|using|inject|layout|inherits|implements|attribute|rendermode|namespace|typeparam|model|preservewhitespace))\b([^\n]*)",
            (1, CodeScopes.RazorTransition), (2, EmbeddedCSharp)),
        Rule(@"(@)(if|foreach|for|while|switch|using|lock|try|do)\b([^\n]*)",
            (1, CodeScopes.RazorTransition), (2, ScopeName.ControlKeyword), (3, EmbeddedCSharp)),
        Rule(@"^[ \t]*\}?[ \t]*(else(?:[ \t]+if)?)\b([^\n]*)", (1, ScopeName.ControlKeyword), (2, EmbeddedCSharp)),
        Rule(@"(@)(\([^\n]*?\))(?=[\s""<]|$)", (1, CodeScopes.RazorTransition), (2, EmbeddedCSharp)),
        Rule(@"(?<![\w@])(@)([A-Za-z_]\w*(?:\??\.[A-Za-z_]\w*|\([^\(\)\n]*\)|\[[^\]\n]*\])*)",
            (1, CodeScopes.RazorTransition), (2, EmbeddedCSharp)),
        // Namespaced component tags start lowercase, so match any dotted identifier before plain HTML.
        Tag("(?:[A-Za-z_]\\w*(?:\\.[A-Za-z_]\\w*)+|[A-Z]\\w*)", CodeScopes.RazorComponent),
        Tag("[a-z][\\w-]*", ScopeName.HtmlElementName),
        Rule(@"(?i)&\#?[a-z0-9]+?;", (0, ScopeName.HtmlEntity))
    ];

    /// <summary>
    /// An opening, closing, or self-closing tag. Directive attributes such as <c>@ref</c> and
    /// <c>@bind-Value:event</c> get the Razor color; other attributes get the attribute color.
    /// </summary>
    private static LanguageRule Tag(string namePattern, string nameScope) => Rule(
        $$"""
        (?xs)(</?)({{namePattern}})
        (?:
            \s+(@[\w:.-]+)\s*(=)\s*({{AttributeValue}})
          | \s+([\w:.-]+)\s*(=)\s*({{AttributeValue}})
          | \s+(@[\w:.-]+)
          | \s+([\w:.-]+)
        )*
        \s*(/?>)
        """,
        (1, ScopeName.HtmlTagDelimiter), (2, nameScope),
        (3, CodeScopes.RazorTransition), (4, ScopeName.HtmlOperator), (5, ScopeName.HtmlAttributeValue),
        (6, ScopeName.HtmlAttributeName), (7, ScopeName.HtmlOperator), (8, ScopeName.HtmlAttributeValue),
        (9, CodeScopes.RazorTransition), (10, ScopeName.HtmlAttributeName),
        (11, ScopeName.HtmlTagDelimiter));

    // A Razor expression in a quoted value can contain its own quoted strings, as in
    // Ground="@("world-elevation")". Allow @(...) to carry quoted strings and nested calls
    // without closing the attribute early. The nesting is expanded to three levels; deeper
    // expressions remain a known limit. Parentheses inside character classes are escaped so
    // ColorCode's capture counter does not mistake them for capture groups.
    private const string AttributeValue = """
        "(?:[^"@]|@\((?:[^\(\)"']|"[^"]*"|'[^']*'|\((?:[^\(\)"']|"[^"]*"|'[^']*'|\((?:[^\(\)"']|"[^"]*"|'[^']*')*\))*\))*\)|@(?!\())*"
        | '[^']*'
        | [^\s"'>/]+
        """;
    private const string EmbeddedCSharp = ScopeName.LanguagePrefix + CSharpLanguage.LanguageId;
}
