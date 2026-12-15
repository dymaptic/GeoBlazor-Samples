using ColorCode;
using ColorCode.Common;
using static dymaptic.GeoBlazor.Sample.Shared.CodeHighlighting.CSharpLanguage;

namespace dymaptic.GeoBlazor.Sample.Shared.CodeHighlighting;

/// <summary>
/// Shell commands such as <c>dotnet add package</c>. ColorCode has no shell language, and the
/// site used its PowerShell rules before, which do not know <c>#</c> comments or <c>--flags</c>.
/// </summary>
public sealed class BashLanguage : ILanguage
{
    public const string LanguageId = "gb-bash";

    public string Id => LanguageId;
    public string Name => "Bash";
    public string CssClassName => "bash";
    public string FirstLinePattern => null!;
    public IList<LanguageRule> Rules { get; } = BuildRules();

    public bool HasAlias(string lang) => lang is "bash" or "shell" or "sh";

    private static List<LanguageRule> BuildRules() =>
    [
        Rule(@"(?<![\w$])(\#[^\n]*)", (1, ScopeName.Comment)),
        Rule(@"""(?:\\.|[^""\\])*""|'[^']*'", (0, ScopeName.String)),
        Rule(@"\$\{[^}\n]*\}|\$[A-Za-z_]\w*|\$[0-9@#?*!]", (0, CodeScopes.Variable)),
        Rule(@"\b(if|then|else|elif|fi|for|while|until|do|done|case|esac|in|function|return)\b",
            (1, ScopeName.ControlKeyword)),
        // The command is the first word of a line or the first word after |, &&, or ;. A line
        // after a trailing "\" continues the previous command, so its first word is an argument.
        Rule(@"(?:(?<!\\\r?\n)^[ \t]*|(?<=(?:\||&&|;)[ \t]*))([A-Za-z_.~/][\w.\-/]*)", (1, CodeScopes.Method)),
        Rule(@"(?<=\s)(--?[A-Za-z][\w-]*)", (1, CodeScopes.Parameter))
    ];
}
