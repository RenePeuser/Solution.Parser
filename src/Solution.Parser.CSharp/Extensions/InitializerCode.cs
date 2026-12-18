using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Solution.Parser.CSharp
{
    /// <summary>
    /// The code of a file that sits in no body: field and property initializers, parameter defaults, enum
    /// values, attribute arguments and the arguments a constructor passes to <c>base(...)</c> or <c>this(...)</c>.
    /// The file wide lists add it to what the members report, so <c>tree.StringLiterals</c> is every string of
    /// the file, not only those in methods.
    /// </summary>
    internal sealed record InitializerCode(ImmutableList<Invocation> Invocations,
                                           ImmutableList<ObjectCreation> ObjectCreations,
                                           ImmutableList<StringLiteral> StringLiterals,
                                           ImmutableList<MemberAccess> MemberAccesses,
                                           ImmutableList<Lambda> Lambdas,
                                           ImmutableList<Expression> Expressions)
    {
        internal static InitializerCode Empty { get; } = new([], [], [],
                                                             [], [], []);
    }

    internal static class InitializerCodeExtensions
    {
        internal static InitializerCode ToInitializerCode(this SyntaxNode root,
                                                          string filePath)
        {
            var roots = root.DescendantNodes(descendIntoChildren: node => !IsBody(node))
                            .Where(IsInitializerRoot)
                            .OfType<ExpressionSyntax>()
                            .ToList();

            if (roots.Count == 0)
            {
                return InitializerCode.Empty;
            }

            var body = roots.ToExpressionsBody(filePath);

            return new InitializerCode(body.Invocations,
                                       body.ObjectCreations,
                                       body.StringLiterals,
                                       body.MemberAccesses,
                                       body.Lambdas,
                                       roots.SelectMany(r => r.ToExpression(filePath).DescendantsAndSelf()).ToImmutableList());
        }

        /// <summary>What the members report themselves: bodies, expression bodies and top level statements.</summary>
        private static bool IsBody(SyntaxNode node)
        {
            return node is BlockSyntax or ArrowExpressionClauseSyntax or GlobalStatementSyntax;
        }

        private static bool IsInitializerRoot(SyntaxNode node)
        {
            return node.Parent switch
            {
                EqualsValueClauseSyntax => true,
                AttributeArgumentSyntax => true,
                ArgumentSyntax { Parent.Parent: ConstructorInitializerSyntax or PrimaryConstructorBaseTypeSyntax } => true,
                _ => false
            };
        }
    }
}
