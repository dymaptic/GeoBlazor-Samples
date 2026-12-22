using System.Text.RegularExpressions;
using ColorCode;
using ColorCode.Common;
using ColorCode.Compilation;
using ColorCode.Parsing;
using Scope = ColorCode.Parsing.Scope;

namespace dymaptic.GeoBlazor.Sample.Shared.CodeHighlighting;

/// <summary>
/// Parses code and recursively parses embedded languages (such as C# inside a Razor
/// <c>@code</c> block). This replaces ColorCode's built-in <c>LanguageParser</c>, which
/// applies a nested language's offset once per captured top-level scope instead of once,
/// multiplying the offset and scrambling every token after the first multi-capture match.
/// </summary>
public sealed class CodeHighlightingLanguageParser : ILanguageParser
{
    private readonly LanguageCompiler _compiler = new(new Dictionary<string, CompiledLanguage>(),
        new ReaderWriterLockSlim());

    private readonly ILanguageRepository _repository;

    public CodeHighlightingLanguageParser()
    {
        LanguageRepository repository = new(new Dictionary<string, ILanguage>());
        foreach (ILanguage language in Languages.All)
        {
            repository.Load(language);
        }
        _repository = repository;
    }

    public void Parse(string sourceCode, ILanguage language, Action<string, IList<Scope>> parseHandler)
    {
        if (!string.IsNullOrEmpty(sourceCode))
        {
            Parse(sourceCode, _compiler.Compile(language), parseHandler);
        }
    }

    private void Parse(string sourceCode, CompiledLanguage compiledLanguage, Action<string, IList<Scope>> parseHandler)
    {
        Match match = compiledLanguage.Regex.Match(sourceCode);
        if (!match.Success)
        {
            parseHandler(sourceCode, []);
            return;
        }

        int position = 0;
        while (match.Success)
        {
            string between = sourceCode[position..match.Index];
            if (between.Length > 0)
            {
                parseHandler(between, []);
            }

            string text = sourceCode.Substring(match.Index, match.Length);
            if (text.Length > 0)
            {
                IList<Scope> scopes = CreateScopeTree(GetScopes(match, match.Index, compiledLanguage));
                parseHandler(text, scopes);
            }

            position = match.Index + match.Length;
            match = match.NextMatch();
        }

        string tail = sourceCode[position..];
        if (tail.Length > 0)
        {
            parseHandler(tail, []);
        }
    }

    private List<Scope> GetScopes(Match match, int currentIndex, CompiledLanguage compiledLanguage)
    {
        List<Scope> scopes = [];
        for (int groupIndex = 0; groupIndex < match.Groups.Count; groupIndex++)
        {
            Group group = match.Groups[groupIndex];
            if (group.Length <= 0 || groupIndex >= compiledLanguage.Captures.Count)
            {
                continue;
            }

            string? scopeName = compiledLanguage.Captures[groupIndex];
            if (string.IsNullOrEmpty(scopeName))
            {
                continue;
            }

            foreach (Capture capture in group.Captures)
            {
                int index = capture.Index - currentIndex;
                if (scopeName.StartsWith('&'))
                {
                    AppendEmbeddedScopes(capture.Value, index, scopeName[1..], scopes);
                }
                else
                {
                    scopes.Add(new Scope(scopeName, index, capture.Length));
                }
            }
        }

        return scopes;
    }

    private void AppendEmbeddedScopes(string source, int offset, string languageId, ICollection<Scope> scopes)
    {
        ILanguage? language = _repository.FindById(languageId)
            ?? throw new InvalidOperationException($"The embedded language '{languageId}' was not found.");
        CompiledLanguage compiledLanguage = _compiler.Compile(language);
        Match match = compiledLanguage.Regex.Match(source);
        while (match.Success)
        {
            List<Scope> nested = CreateScopeTree(GetScopes(match, 0, compiledLanguage));
            foreach (Scope scope in nested)
            {
                Shift(scope, offset);
                scopes.Add(scope);
            }
            match = match.NextMatch();
        }
    }

    private static List<Scope> CreateScopeTree(IEnumerable<Scope> capturedScopes)
    {
        List<Scope> sorted = capturedScopes.OrderBy(scope => scope.Index).ToList();
        List<Scope> tree = [];
        Scope? current = null;
        foreach (Scope scope in sorted)
        {
            if (current is null)
            {
                tree.Add(scope);
                current = scope;
                continue;
            }

            if (scope.Index >= current.Index && scope.Index + scope.Length <= current.Index + current.Length)
            {
                current.AddChild(scope);
                current = scope;
                continue;
            }

            current = current.Parent;
            while (current is not null &&
                !(scope.Index >= current.Index && scope.Index + scope.Length <= current.Index + current.Length))
            {
                current = current.Parent;
            }

            if (current is not null)
            {
                current.AddChild(scope);
            }
            else
            {
                tree.Add(scope);
            }
            current = scope;
        }

        return tree;
    }

    private static void Shift(Scope scope, int offset)
    {
        scope.Index += offset;
        foreach (Scope child in scope.Children)
        {
            Shift(child, offset);
        }
    }
}
