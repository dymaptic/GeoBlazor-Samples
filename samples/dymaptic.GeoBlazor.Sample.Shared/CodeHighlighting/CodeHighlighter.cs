using System.Net;
using System.Text.RegularExpressions;
using ColorCode;
using ColorCode.Parsing;

namespace dymaptic.GeoBlazor.Sample.Shared.CodeHighlighting;

/// <summary>
/// Turns a code sample into HTML whose tokens carry <c>tok-*</c> classes. The page's CSS colors
/// those classes from theme variables, so one render serves both light and dark mode.
/// </summary>
public static partial class CodeHighlighter
{
    private static readonly ILanguageParser _parser;

    static CodeHighlighter()
    {
        // Registering lets one language embed another through a "&id" capture name.
        foreach (ILanguage language in _customLanguages)
        {
            Languages.Load(language);
        }
        _parser = new CodeHighlightingLanguageParser();
    }

    public static string Highlight(string code, string languageId)
    {
        string trimmed = LeadingBlankLines().Replace(code, string.Empty).TrimEnd();
        if (trimmed.Length == 0) return string.Empty;

        ILanguage? language = FindLanguage(languageId.ToLowerInvariant());
        if (language is null) return PlainText(trimmed);

        try
        {
            return new HtmlClassFormatter(CodeScopes.ClassNames, _parser).GetHtmlString(trimmed, language);
        }
        catch (Exception)
        {
            // A rule that fails on unexpected input should cost the colors, not the page.
            return PlainText(trimmed);
        }
    }

    private static ILanguage? FindLanguage(string languageId) =>
        _customLanguages.FirstOrDefault(language => language.HasAlias(languageId)) ?? languageId switch
        {
            "javascript" or "js" => Languages.JavaScript,
            "typescript" or "ts" => Languages.Typescript,
            "json" => Languages.FindById(ColorCode.Common.LanguageId.Json),
            "css" => Languages.Css,
            "xml" => Languages.Xml,
            "sql" => Languages.Sql,
            "java" => Languages.Java,
            "cpp" or "c++" => Languages.Cpp,
            "python" or "py" => Languages.Python,
            "powershell" or "ps1" or "pwsh" => Languages.PowerShell,
            _ => null
        };

    private static string PlainText(string code) => $"<div><pre>{WebUtility.HtmlEncode(code)}</pre></div>";

    // Samples are written as Code="@(@"\n..."), so they start with a newline the reader never sees.
    [GeneratedRegex(@"\A(?:[ \t]*\r?\n)+")]
    private static partial Regex LeadingBlankLines();

    private static readonly ILanguage[] _customLanguages =
        [new CSharpLanguage(), new RazorLanguage(), new BashLanguage()];
}
