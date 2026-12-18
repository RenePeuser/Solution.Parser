using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Solution.Parser.Analyzer;
using Solution.Parser.CodeFixes;
using Solution.Parser.Project;
using RoslynProject = Microsoft.CodeAnalysis.Project;

namespace Solution.Parser.Analyzer.Test
{
    /// <summary>Compiles a source against the real Solution.Parser.Project assembly, runs the analyzer over it and applies its code fix.</summary>
    internal static class AnalyzerHarness
    {
        private static readonly ImmutableArray<MetadataReference> References = LoadReferences();

        public static async Task<ImmutableArray<Diagnostic>> DiagnosticsAsync(string source)
        {
            var project = CreateProject(source);
            var compilation = (await project.GetCompilationAsync())!;

            var errors = compilation.GetDiagnostics().Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).ToList();
            Assert.IsEmpty(errors, "The test source does not compile: " + string.Join(Environment.NewLine, errors));

            return await compilation.WithAnalyzers(ImmutableArray.Create<DiagnosticAnalyzer>(new SP0001_UseMsBuildNamesAnalyzer()))
                                    .GetAnalyzerDiagnosticsAsync();
        }

        /// <summary>The titles of the fixes offered for the first diagnostic.</summary>
        public static async Task<IReadOnlyList<string>> FixTitlesAsync(string source)
        {
            return (await FixesAsync(source)).Actions.Select(action => action.Title).ToList();
        }

        /// <summary>The text of the document after the fix with the given title.</summary>
        public static async Task<string> FixAsync(string source,
                                                  string title)
        {
            var (document, actions) = await FixesAsync(source);
            var action = actions.Single(candidate => candidate.Title == title);
            var operations = await action.GetOperationsAsync(CancellationToken.None);
            var changed = operations.OfType<ApplyChangesOperation>().Single().ChangedSolution;

            return (await changed.GetDocument(document.Id)!.GetTextAsync()).ToString();
        }

        private static async Task<(Document Document, IReadOnlyList<CodeAction> Actions)> FixesAsync(string source)
        {
            var diagnostics = await DiagnosticsAsync(source);
            Assert.IsNotEmpty(diagnostics, "The analyzer reported nothing, so there is nothing to fix.");

            var document = CreateProject(source).Documents.Single();
            var actions = new List<CodeAction>();
            var diagnostic = diagnostics[0];
            var context = new CodeFixContext(document, diagnostic, (action, _) => actions.Add(action), CancellationToken.None);

            await new SP0001_UseMsBuildNamesCodeFix().RegisterCodeFixesAsync(context);

            return (document, actions);
        }

        private static RoslynProject CreateProject(string source)
        {
            var workspace = new AdhocWorkspace();
            var projectId = ProjectId.CreateNewId();

            var solution = workspace.CurrentSolution
                                    .AddProject(projectId, "TestProject", "TestProject", LanguageNames.CSharp)
                                    .WithProjectCompilationOptions(projectId, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable))
                                    .WithProjectParseOptions(projectId, new CSharpParseOptions(LanguageVersion.Latest))
                                    .WithProjectMetadataReferences(projectId, References)
                                    .AddDocument(DocumentId.CreateNewId(projectId), "Test0.cs", SourceText.From(source));

            return solution.GetProject(projectId)!;
        }

        private static ImmutableArray<MetadataReference> LoadReferences()
        {
            var platform = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator);
            var parser = typeof(MsBuildFile).Assembly;
            var parserAssemblies = parser.GetReferencedAssemblies()
                                         .Where(name => name.Name!.StartsWith("Solution.Parser", StringComparison.Ordinal))
                                         .Select(Assembly.Load)
                                         .Append(parser)
                                         .Select(assembly => assembly.Location);

            return platform.Concat(parserAssemblies)
                           .Distinct(StringComparer.OrdinalIgnoreCase)
                           .Select(path => (MetadataReference)MetadataReference.CreateFromFile(path))
                           .ToImmutableArray();
        }
    }
}
