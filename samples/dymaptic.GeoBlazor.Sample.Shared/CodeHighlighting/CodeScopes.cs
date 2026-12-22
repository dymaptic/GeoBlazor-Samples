using ColorCode.Common;
using ColorCode.Styling;
using Style = ColorCode.Styling.Style;

namespace dymaptic.GeoBlazor.Sample.Shared.CodeHighlighting;

/// <summary>
/// Scope names the custom languages assign, and the CSS class each scope renders as.
/// Colors live in <c>wwwroot/css/variables.css</c>, so no color is set here.
/// </summary>
public static class CodeScopes
{
    // ColorCode has no scope names for these, so they are ours.
    public const string Method = "Method";
    public const string Variable = "Variable";
    public const string Parameter = "Parameter";
    public const string RazorTransition = "Razor Transition";
    public const string RazorComponent = "Razor Component";

    /// <summary>
    /// Maps every scope any supported language emits to a <c>tok-*</c> class. A scope missing
    /// from this dictionary renders as plain text, which is how the old C# blocks lost most color.
    /// </summary>
    public static StyleDictionary ClassNames { get; } = new()
    {
        Scope(ScopeName.PlainText, "tok-text"),
        Scope(ScopeName.Comment, "tok-comment"),
        Scope(ScopeName.XmlDocComment, "tok-comment"),
        Scope(ScopeName.XmlDocTag, "tok-doc-tag"),
        Scope(ScopeName.HtmlComment, "tok-comment"),
        Scope(ScopeName.XmlComment, "tok-comment"),
        Scope(ScopeName.Keyword, "tok-keyword"),
        Scope(ScopeName.PreprocessorKeyword, "tok-keyword"),
        Scope(ScopeName.ControlKeyword, "tok-control"),
        Scope(ScopeName.PseudoKeyword, "tok-keyword"),
        Scope(ScopeName.Type, "tok-type"),
        Scope(ScopeName.ClassName, "tok-type"),
        Scope(ScopeName.NameSpace, "tok-namespace"),
        Scope(Method, "tok-method"),
        Scope(ScopeName.BuiltinFunction, "tok-method"),
        Scope(ScopeName.SqlSystemFunction, "tok-method"),
        Scope(Variable, "tok-variable"),
        Scope(Parameter, "tok-parameter"),
        Scope(ScopeName.String, "tok-string"),
        Scope(ScopeName.StringCSharpVerbatim, "tok-string"),
        Scope(ScopeName.StringEscape, "tok-string"),
        Scope(ScopeName.Number, "tok-number"),
        Scope(ScopeName.HtmlTagDelimiter, "tok-delimiter"),
        Scope(ScopeName.HtmlElementName, "tok-tag"),
        Scope(ScopeName.HtmlAttributeName, "tok-attribute"),
        Scope(ScopeName.HtmlOperator, "tok-delimiter"),
        Scope(ScopeName.HtmlAttributeValue, "tok-string"),
        Scope(ScopeName.HtmlEntity, "tok-number"),
        Scope(ScopeName.HtmlServerSideScript, "tok-razor"),
        Scope(RazorTransition, "tok-razor"),
        Scope(RazorComponent, "tok-tag"),
        Scope(ScopeName.XmlDelimiter, "tok-delimiter"),
        Scope(ScopeName.XmlName, "tok-tag"),
        Scope(ScopeName.XmlAttribute, "tok-attribute"),
        Scope(ScopeName.XmlAttributeQuotes, "tok-string"),
        Scope(ScopeName.XmlAttributeValue, "tok-string"),
        Scope(ScopeName.XmlCDataSection, "tok-string"),
        Scope(ScopeName.JsonKey, "tok-attribute"),
        Scope(ScopeName.JsonString, "tok-string"),
        Scope(ScopeName.JsonNumber, "tok-number"),
        Scope(ScopeName.JsonConst, "tok-keyword"),
        Scope(ScopeName.CssSelector, "tok-tag"),
        Scope(ScopeName.CssPropertyName, "tok-attribute"),
        Scope(ScopeName.CssPropertyValue, "tok-string"),
        Scope(ScopeName.PowerShellCommand, "tok-method"),
        Scope(ScopeName.PowerShellParameter, "tok-parameter"),
        Scope(ScopeName.PowerShellVariable, "tok-variable"),
        Scope(ScopeName.PowerShellType, "tok-type"),
        Scope(ScopeName.PowerShellOperator, "tok-delimiter"),
        Scope(ScopeName.PowerShellAttribute, "tok-type")
    };

    private static Style Scope(string scopeName, string className) => new(scopeName) { ReferenceName = className };
}
