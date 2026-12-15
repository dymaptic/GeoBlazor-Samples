using ColorCode;
using ColorCode.Common;

namespace dymaptic.GeoBlazor.Sample.Shared.CodeHighlighting;

/// <summary>
/// C# rules that color types, methods, and variables as well as keywords. ColorCode's built-in
/// C# language colors only keywords, strings, numbers, and comments, which left most of a block
/// in the default text color.
/// </summary>
/// <remarks>
/// ColorCode joins every rule into one alternation. The leftmost match wins, and at the same
/// position the earlier rule wins, so the order below is load-bearing: comments and strings first,
/// then keyword-led rules, then identifier rules from most to least specific. Without a compiler
/// this is a heuristic: a PascalCase name is a type unless its position says otherwise.
/// ColorCode counts a rule's capture groups by counting "(" characters, including ones inside a
/// character class, so always escape "(" in a class as <c>\(</c>. An unescaped one shifts the
/// scope of every rule after it.
/// </remarks>
public sealed class CSharpLanguage : ILanguage
{
    public const string LanguageId = "gb-csharp";

    public string Id => LanguageId;
    public string Name => "C#";
    public string CssClassName => "csharp";
    public string FirstLinePattern => null!;
    public IList<LanguageRule> Rules { get; } = BuildRules();

    public bool HasAlias(string lang) => lang is "csharp" or "cs" or "c#";

    private static List<LanguageRule> BuildRules() =>
    [
        Rule(@"/\*([^*]|[\r\n]|(\*+([^*/]|[\r\n])))*\*+/", (0, ScopeName.Comment)),
        Rule(@"(///)(?:\s*?(<[/a-zA-Z0-9\s""=]+>))*([^\r\n]*)",
            (1, ScopeName.XmlDocTag), (2, ScopeName.XmlDocTag), (3, ScopeName.XmlDocComment)),
        Rule(@"(//.*?)\r?$", (1, ScopeName.Comment)),
        Rule(@"(?s)\$*"""""".*?""""""", (0, ScopeName.String)),
        Rule(@"(?s)(?:\$@|@\$|@)""(?:""""|.)*?""(?!"")", (0, ScopeName.StringCSharpVerbatim)),
        Rule(@"\$?""(?:\\.|[^""\\\n])*""", (0, ScopeName.String)),
        Rule(@"'(?:\\.|[^'\\\n])'", (0, ScopeName.String)),
        Rule(@"^\s*(\#(?:define|elif|else|endif|endregion|error|if|line|nullable|pragma|region|undef|warning)).*?$",
            (1, ScopeName.PreprocessorKeyword)),
        Rule(@"\b(class|record|struct|interface|enum)(?:\s+(class|struct))?\s+(" + Identifier + ")",
            (1, ScopeName.Keyword), (2, ScopeName.Keyword), (3, ScopeName.Type)),
        Rule(@"\b(namespace|using)\s+(?!var\b|static\b|await\b)([A-Za-z_][\w.]*)(?=\s*[;{]|\s*$)",
            (1, ScopeName.Keyword), (2, ScopeName.NameSpace)),
        Rule(@"\b(new)\s+([A-Z]\w*)", (1, ScopeName.Keyword), (2, ScopeName.Type)),
        Rule(@"\b(if|else|switch|case|for|foreach|while|do|break|continue|return|goto|throw|try|catch|finally|yield|await)\b",
            (1, ScopeName.ControlKeyword)),
        Rule(@"\b(abstract|as|async|base|bool|byte|char|checked|const|decimal|default|delegate|double|dynamic|enum|event|explicit|extern|false|file|fixed|float|get|global|implicit|in|init|int|internal|is|lock|long|nameof|new|nint|notnull|nuint|null|object|operator|out|override|params|partial|private|protected|public|readonly|record|ref|required|sbyte|scoped|sealed|set|short|sizeof|stackalloc|static|string|this|true|typeof|uint|ulong|unchecked|unmanaged|unsafe|ushort|using|var|virtual|void|volatile|when|where|with)\b",
            (1, ScopeName.Keyword)),
        // An attribute on its own line, such as [Parameter] or [BlogPost(...)].
        Rule(@"(?<=^[ \t]*\[\s*)([A-Z]\w*)(?=\s*[\]\(,])", (1, ScopeName.Type)),
        // A call or declaration: the name is followed by optional type arguments, then "(".
        Rule(@"\b(" + Identifier + @")(?=\s*(?:<[\w\s,.<>?\[\]]*>)?\s*\()", (1, CodeScopes.Method)),
        // A property set in an initializer or a named assignment, such as "Id = graphicId".
        Rule(@"\b([A-Z]\w*)(?=\s*=(?![=>]))", (1, CodeScopes.Variable)),
        // A member reached through ".", such as "report.VehicleId" or "VehicleStatus.Stale".
        Rule(@"(?<=\.)(" + Identifier + ")", (1, CodeScopes.Variable)),
        // A declared name, which follows its type: "int VehicleId," or "List<T> Items)".
        Rule(@"(?<=[\w>\]?]\s+)([A-Z]\w*)(?=\s*[;=,){]|\s*$)", (1, CodeScopes.Variable)),
        Rule(@"\b([A-Z]\w*)\b", (1, ScopeName.Type)),
        Rule(@"\b([a-z_]\w*)\b", (1, CodeScopes.Variable)),
        Rule(@"\b(0[xX][0-9a-fA-F_]+|[0-9][0-9_]*(?:\.[0-9]+)?(?:[eE][+-]?[0-9]+)?[fFdDmMuUlL]{0,2})\b",
            (1, ScopeName.Number))
    ];

    private const string Identifier = @"[A-Za-z_]\w*";

    internal static LanguageRule Rule(string regex, params (int Group, string Scope)[] captures) =>
        new(regex, captures.ToDictionary(c => c.Group, c => c.Scope));
}
