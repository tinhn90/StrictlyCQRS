using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Strictly.CQRS.Analyzers.Tests;

internal sealed record GeneratorRun(Compilation Compilation, ImmutableArray<Diagnostic> GeneratorDiagnostics, GeneratorDriverRunResult Result)
{
    public string GeneratedText(string hintNameSuffix) =>
        Result.Results.Single().GeneratedSources.Single(s => s.HintName.EndsWith(hintNameSuffix, StringComparison.Ordinal)).SourceText.ToString();

    public IEnumerable<string> HintNames => Result.Results.Single().GeneratedSources.Select(s => s.HintName);

    /// <summary>The method the first <c>.Send(</c> call in <paramref name="fileName"/> binds to.</summary>
    public IMethodSymbol SendTarget(string fileName, int index = 0)
    {
        var tree = Compilation.SyntaxTrees.Single(t => t.FilePath == fileName);
        var model = Compilation.GetSemanticModel(tree);
        var invocation = tree.GetRoot().DescendantNodes().OfType<InvocationExpressionSyntax>()
            .Where(i => i.Expression is MemberAccessExpressionSyntax { Name.Identifier.Text: "Send" })
            .ElementAt(index);
        var symbol = model.GetSymbolInfo(invocation).Symbol as IMethodSymbol;
        Assert.NotNull(symbol);
        return symbol!.ReducedFrom ?? symbol;
    }
}

internal static class CompilationHelper
{
    private static readonly ImmutableArray<MetadataReference> References = LoadReferences();

    public static CSharpCompilation Create(params (string Name, string Source)[] files) =>
        CSharpCompilation.Create(
            "TestAssembly",
            files.Select(f => CSharpSyntaxTree.ParseText(
                f.Source,
                new CSharpParseOptions(LanguageVersion.Latest, DocumentationMode.Diagnose),
                path: f.Name)),
            References,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));

    public static GeneratorRun RunGenerator(params (string Name, string Source)[] files)
    {
        var compilation = Create(files);
        GeneratorDriver driver = CSharpGeneratorDriver.Create(new SendOverloadGenerator());
        driver = driver.RunGeneratorsAndUpdateCompilation(compilation, out var output, out var diagnostics);
        return new GeneratorRun(output, diagnostics, driver.GetRunResult());
    }

    public static async Task<ImmutableArray<Diagnostic>> RunAnalyzer(params (string Name, string Source)[] files)
    {
        var compilation = Create(files);
        var withAnalyzers = compilation.WithAnalyzers(ImmutableArray.Create<DiagnosticAnalyzer>(new HandlerAnalyzer()));
        var diagnostics = await withAnalyzers.GetAnalyzerDiagnosticsAsync();
        return diagnostics.Where(d => d.Id.StartsWith("STRICT", StringComparison.Ordinal)).ToImmutableArray();
    }

    /// <summary>Compiler errors and warnings, ignoring "missing XML comment" on test sources.</summary>
    public static IEnumerable<Diagnostic> Problems(Compilation compilation) =>
        compilation.GetDiagnostics().Where(d => d.Severity >= DiagnosticSeverity.Warning && d.Id != "CS1591");

    private static ImmutableArray<MetadataReference> LoadReferences()
    {
        var trusted = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator);
        return trusted
            .Where(p => Path.GetFileName(p) is var n && (n.StartsWith("System.", StringComparison.Ordinal) || n is "mscorlib.dll" or "netstandard.dll"))
            .Append(typeof(ISender).Assembly.Location)
            .Select(p => (MetadataReference)MetadataReference.CreateFromFile(p))
            .ToImmutableArray();
    }
}
