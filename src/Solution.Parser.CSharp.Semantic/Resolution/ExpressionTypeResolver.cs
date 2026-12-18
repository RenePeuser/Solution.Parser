using System.Linq;
using System.Runtime.CompilerServices;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace Solution.Parser.CSharp
{
    /// <summary>
    /// Asks the compiler which type one <see cref="Expression"/> has: finds its node by the span the record
    /// carries and reads the type the compiler gives it. Each expression is resolved once.
    /// </summary>
    internal static class ExpressionTypeResolver
    {
        private static readonly ConditionalWeakTable<Expression, ResolvedType> Resolved = new();

        internal static TypeReference? TypeOf(Expression expression,
                                              string member)
        {
            if (Resolved.TryGetValue(expression, out var cached))
            {
                return cached.Type;
            }

            if (!SemanticRegistry.TryGet(expression, out var workspace, out var projectKey))
            {
                throw SymbolsNotLoaded.Exception(member);
            }

            var resolved = new ResolvedType(Resolve(expression, workspace, projectKey));
            Resolved.AddOrUpdate(expression, resolved);

            return resolved.Type;
        }

        private static TypeReference? Resolve(Expression expression,
                                              Workspace workspace,
                                              string projectKey)
        {
            var project = workspace.Compilation(projectKey);

            if (!project.TreesByPath.TryGetValue(expression.FilePath, out var tree))
            {
                return null;
            }

            var span = new TextSpan(expression.Location.SpanStart, expression.Location.SpanLength);

            var node = tree.GetRoot()
                           .FindNode(span, getInnermostNodeForTie: true)
                           .AncestorsAndSelf()
                           .OfType<ExpressionSyntax>()
                           .FirstOrDefault(n => n.Span == span);

            if (node is null)
            {
                return null;
            }

            // A target typed new(), a lambda or a null has no type of its own, only the one it is converted to.
            var info = workspace.SemanticModel(tree, project.Compilation).GetTypeInfo(node);
            var type = info.Type ?? info.ConvertedType;

            return type is null or IErrorTypeSymbol
                       ? null
                       : TypeReference.Parse(type.ToDisplayString(SymbolToModel.TypeFormat)) with
                       {
                           Location = expression.Location
                       };
        }

        private sealed record ResolvedType(TypeReference? Type);
    }
}
