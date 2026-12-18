using System;
using System.Diagnostics;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace Solution.Parser.CSharp
{
    /// <summary>
    /// A part of an element with its own text and location: the <see cref="DeclarationWithModifiers.Header"/>
    /// of a declaration, the <see cref="DeclarationBase.Identifier"/> of a name, the
    /// <see cref="Invocation.Segment"/> of a chained call. A finding that quotes a part points at exactly
    /// that part, not at the whole element.
    /// </summary>
    [DebuggerDisplay("{SourceCode}")]
    public sealed record CodePart : CodeElement
    {
        internal static CodePart Of(SourceText text,
                                    TextSpan span,
                                    string filePath)
        {
            var lines = text.Lines.GetLinePositionSpan(span);

            return new CodePart
            {
                Slice = new SourceSlice(text, span),
                FilePath = filePath,
                Location = new CodeLocation(filePath,
                                                   lines.Start.Line + 1,
                                                   lines.Start.Character + 1,
                                                   lines.End.Line + 1,
                                                   lines.End.Character + 1,
                                                   span.Start,
                                                   span.Length)
            };
        }

        /// <summary>The text of the part, so <c>$"Task.Delay({call.ArgumentList})"</c> writes the code, not the record.</summary>
        public override string ToString()
        {
            return SourceCode;
        }
    }

    /// <summary>
    /// Where the header and the identifier of a declaration sit, kept as spans into the file text the
    /// element shares anyway, and turned into a <see cref="CodePart"/> only when a rule asks.
    /// </summary>
    internal sealed class DeclarationSpans(SourceText text,
                                           TextSpan header,
                                           TextSpan identifier,
                                           TextSpan arguments = default)
    {
        internal CodePart Header(string filePath) => CodePart.Of(text, header, filePath);

        internal CodePart Identifier(string filePath) => CodePart.Of(text, identifier, filePath);

        internal CodePart Arguments(string filePath) => CodePart.Of(text, arguments, filePath);

        internal static DeclarationSpans Of(SyntaxNode node)
        {
            var text = node.SyntaxTree.GetText();
            var identifier = IdentifierOf(node);

            // A part never leaves the element: whatever the syntax looks like, the header stays inside the node.
            var scope = node switch
            {
                ParameterListSyntax { Parent: TypeDeclarationSyntax owner } => owner,
                VariableDeclaratorSyntax { Parent.Parent: BaseFieldDeclarationSyntax field } => field,
                InvocationExpressionSyntax { Expression: MemberBindingExpressionSyntax binding } => (SyntaxNode?)ConditionalOf(binding) ?? node,
                _ => node
            };

            var start = Math.Clamp(HeaderStartOf(node), scope.SpanStart, scope.Span.End);
            var end = Math.Clamp(HeaderEndOf(node, identifier), start, scope.Span.End);

            return new DeclarationSpans(text, TextSpan.FromBounds(start, end), identifier, ArgumentsOf(node));
        }

        /// <summary>
        /// The arguments of a call or an attribute without the parentheses, <c>x, token</c> in <c>Go(x, token)</c>;
        /// an empty span right after the <c>(</c> when there are none, or after the name of an attribute without any.
        /// </summary>
        private static TextSpan ArgumentsOf(SyntaxNode node)
        {
            return node switch
            {
                InvocationExpressionSyntax { ArgumentList: var list } => Between(list.OpenParenToken, list.Arguments),
                AttributeSyntax { ArgumentList: { } list } => Between(list.OpenParenToken, list.Arguments),
                AttributeSyntax attribute => new TextSpan(attribute.Name.Span.End, 0),
                _ => default
            };
        }

        private static TextSpan Between<TArgument>(SyntaxToken openParen,
                                                   SeparatedSyntaxList<TArgument> arguments)
            where TArgument : SyntaxNode
        {
            return arguments.Count == 0
                       ? new TextSpan(openParen.Span.End, 0)
                       : TextSpan.FromBounds(arguments[0].SpanStart, arguments[^1].Span.End);
        }

        /// <summary>The first token after the attributes: a modifier, the keyword or the type.</summary>
        private static int HeaderStartOf(SyntaxNode node)
        {
            if (node is ParameterListSyntax { Parent: TypeDeclarationSyntax owner })
            {
                return owner.Identifier.SpanStart;
            }

            if (node is InvocationExpressionSyntax invocation)
            {
                return SegmentStartOf(invocation);
            }

            var declaration = node is VariableDeclaratorSyntax { Parent.Parent: BaseFieldDeclarationSyntax field } ? field : node;

            var first = declaration.ChildNodesAndTokens().FirstOrDefault(child => !child.IsKind(Microsoft.CodeAnalysis.CSharp.SyntaxKind.AttributeList));

            return first == default ? declaration.SpanStart : first.SpanStart;
        }

        private static int HeaderEndOf(SyntaxNode node,
                                       TextSpan identifier)
        {
            return node switch
            {
                ExtensionBlockDeclarationSyntax extension => (extension.ParameterList?.Span ?? extension.Keyword.Span).End,
                TypeDeclarationSyntax type => (type.TypeParameterList?.Span ?? type.Identifier.Span).End,
                BaseMethodDeclarationSyntax method => method.ParameterList.Span.End,
                DelegateDeclarationSyntax @delegate => @delegate.ParameterList.Span.End,
                LocalFunctionStatementSyntax local => local.ParameterList.Span.End,
                IndexerDeclarationSyntax indexer => indexer.ParameterList.Span.End,
                ParameterListSyntax list => list.Span.End,
                InvocationExpressionSyntax invocation => invocation.Span.End,
                _ => identifier.End
            };
        }

        private static TextSpan IdentifierOf(SyntaxNode node)
        {
            return node switch
            {
                ExtensionBlockDeclarationSyntax extension => extension.Keyword.Span,
                BaseTypeDeclarationSyntax type => type.Identifier.Span,
                MethodDeclarationSyntax method => method.Identifier.Span,
                ConstructorDeclarationSyntax constructor => constructor.Identifier.Span,
                DestructorDeclarationSyntax destructor => destructor.Identifier.Span,
                OperatorDeclarationSyntax @operator => @operator.OperatorToken.Span,
                ConversionOperatorDeclarationSyntax conversion => conversion.Type.Span,
                PropertyDeclarationSyntax property => property.Identifier.Span,
                EventDeclarationSyntax @event => @event.Identifier.Span,
                IndexerDeclarationSyntax indexer => indexer.ThisKeyword.Span,
                DelegateDeclarationSyntax @delegate => @delegate.Identifier.Span,
                LocalFunctionStatementSyntax local => local.Identifier.Span,
                VariableDeclaratorSyntax variable => variable.Identifier.Span,
                EnumMemberDeclarationSyntax member => member.Identifier.Span,
                ParameterSyntax parameter => parameter.Identifier.Span,
                ParameterListSyntax { Parent: TypeDeclarationSyntax owner } => owner.Identifier.Span,
                AccessorDeclarationSyntax accessor => accessor.Keyword.Span,
                AttributeSyntax attribute => attribute.Name.Span,
                InvocationExpressionSyntax invocation => NameOf(invocation.Expression),
                SingleVariableDesignationSyntax designation => designation.Identifier.Span,
                _ => node.Span
            };
        }

        /// <summary>
        /// Where a call starts without the call it is chained on: at <c>.Produces</c> in
        /// <c>app.MapGet(...).Produces(401)</c>, at <c>?.Value</c> in <c>Find()?.Value()</c>. A call that is not
        /// made on another call starts where it starts.
        /// </summary>
        private static int SegmentStartOf(InvocationExpressionSyntax invocation)
        {
            return invocation.Expression switch
            {
                MemberAccessExpressionSyntax access when IsCall(access.Expression) => access.OperatorToken.SpanStart,
                MemberBindingExpressionSyntax binding when ConditionalOf(binding) is { } conditional && IsCall(conditional.Expression) => conditional.OperatorToken.SpanStart,
                _ => invocation.SpanStart,
            };
        }

        /// <summary>
        /// The <c>?.</c> a binding belongs to: the nearest one that holds it after its <c>?</c>. In
        /// <c>x?.Split("=").Last()?.Trim()</c> the <c>.Split</c> belongs to the first <c>?.</c>, although the
        /// second one is nearer around it.
        /// </summary>
        private static ConditionalAccessExpressionSyntax? ConditionalOf(MemberBindingExpressionSyntax binding)
        {
            return binding.Ancestors()
                          .OfType<ConditionalAccessExpressionSyntax>()
                          .FirstOrDefault(conditional => conditional.WhenNotNull.Span.Contains(binding.Span));
        }

        private static bool IsCall(ExpressionSyntax expression)
        {
            return expression switch
            {
                InvocationExpressionSyntax => true,
                PostfixUnaryExpressionSyntax suppressed => IsCall(suppressed.Operand),
                ParenthesizedExpressionSyntax parenthesized => IsCall(parenthesized.Expression),
                _ => false
            };
        }

        /// <summary>The method name of a call: <c>MapGet</c> in <c>app.MapGet&lt;T&gt;(...)</c>.</summary>
        private static TextSpan NameOf(ExpressionSyntax expression)
        {
            return expression switch
            {
                MemberAccessExpressionSyntax access => access.Name.Identifier.Span,
                MemberBindingExpressionSyntax binding => binding.Name.Identifier.Span,
                GenericNameSyntax generic => generic.Identifier.Span,
                SimpleNameSyntax name => name.Identifier.Span,
                _ => expression.Span
            };
        }
    }

    /// <summary>Where the header of a statement or a switch expression sits: from its start up to its body.</summary>
    internal static class StatementSpans
    {
        internal static TextSpan HeaderOf(SyntaxNode node)
        {
            if (node is SwitchExpressionSyntax switchExpression)
            {
                return TextSpan.FromBounds(switchExpression.SpanStart, switchExpression.SwitchKeyword.Span.End);
            }

            var end = node switch
            {
                IfStatementSyntax statement => statement.CloseParenToken,
                WhileStatementSyntax statement => statement.CloseParenToken,
                ForStatementSyntax statement => statement.CloseParenToken,
                CommonForEachStatementSyntax statement => statement.CloseParenToken,
                SwitchStatementSyntax { CloseParenToken.RawKind: 0 } statement => statement.Expression.GetLastToken(),
                SwitchStatementSyntax statement => statement.CloseParenToken,
                UsingStatementSyntax statement => statement.CloseParenToken,
                LockStatementSyntax statement => statement.CloseParenToken,
                FixedStatementSyntax statement => statement.CloseParenToken,
                DoStatementSyntax statement => statement.DoKeyword,
                TryStatementSyntax statement => statement.TryKeyword,
                CheckedStatementSyntax statement => statement.Keyword,
                UnsafeStatementSyntax statement => statement.UnsafeKeyword,
                _ => default
            };

            // The first token of the statement itself, after any attributes: await in await foreach, else the keyword.
            var start = node.ChildTokens().FirstOrDefault();

            return end.RawKind == 0 || start.RawKind == 0 || end.Span.End <= start.SpanStart
                       ? node.Span
                       : TextSpan.FromBounds(start.SpanStart, end.Span.End);
        }
    }
}
