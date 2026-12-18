using System.Collections.Immutable;
using System.Composition;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Simplification;
using Solution.Parser.Analyzer;

namespace Solution.Parser.CodeFixes
{
    /// <summary>SP0001: replaces the string with the constant, one action per constant that has the value, and adds the using.</summary>
    [ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(SP0001_UseMsBuildNamesCodeFix)), Shared]
    public sealed class SP0001_UseMsBuildNamesCodeFix : CodeFixProvider
    {
        public override ImmutableArray<string> FixableDiagnosticIds => ImmutableArray.Create(SP0001_UseMsBuildNamesAnalyzer.DiagnosticId);

        public override FixAllProvider GetFixAllProvider()
        {
            return WellKnownFixAllProviders.BatchFixer;
        }

        public override async Task RegisterCodeFixesAsync(CodeFixContext context)
        {
            var root = await context.Document.GetSyntaxRootAsync(context.CancellationToken).ConfigureAwait(false);

            foreach (var diagnostic in context.Diagnostics)
            {
                if (root is null || !diagnostic.Properties.TryGetValue(SP0001_UseMsBuildNamesAnalyzer.ConstantsProperty, out var constants) || constants is null)
                {
                    continue;
                }

                foreach (var constant in constants.Split(SP0001_UseMsBuildNamesAnalyzer.ConstantsSeparator))
                {
                    var title = "Use MsBuildNames." + constant;

                    context.RegisterCodeFix(CodeAction.Create(title,
                                                              cancellationToken => ReplaceAsync(context.Document, diagnostic, constant, cancellationToken),
                                                              equivalenceKey: title),
                                            diagnostic);
                }
            }
        }

        private static async Task<Document> ReplaceAsync(Document document,
                                                         Diagnostic diagnostic,
                                                         string constant,
                                                         CancellationToken cancellationToken)
        {
            var root = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
            var literal = root?.FindNode(diagnostic.Location.SourceSpan, getInnermostNodeForTie: true);

            if (root is null || literal is null)
            {
                return document;
            }

            // Written in full and simplified afterwards: the Simplifier adds the using, or shortens it where one is there.
            var replacement = SyntaxFactory.ParseExpression(MsBuildNameConstants.NamesTypeName + "." + constant)
                                           .WithTriviaFrom(literal)
                                           .WithAdditionalAnnotations(Simplifier.AddImportsAnnotation, Simplifier.Annotation);

            return document.WithSyntaxRoot(root.ReplaceNode(literal, replacement));
        }
    }
}
