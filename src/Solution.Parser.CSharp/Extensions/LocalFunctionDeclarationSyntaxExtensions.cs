using System.Collections.Immutable;
using System.Linq;
using Argument.Check;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Solution.Parser.CSharp
{
    internal static class LocalFunctionDeclarationSyntaxExtensions
    {
        internal static LocalFunction ToLocalFunction(this LocalFunctionStatementSyntax localFunctionSyntax,
                                                      string filePath)
        {
            Throw.IfNull(localFunctionSyntax);

            var name = localFunctionSyntax.Identifier.ValueText;
            var body = localFunctionSyntax.Body.ToMemberBody(localFunctionSyntax.ExpressionBody, filePath);

            return new LocalFunction
            {
                Name = name,
                FullyQualifiedName = localFunctionSyntax.BuildFullyQualifiedName(name),
                ReturnParameter = localFunctionSyntax.ReturnType.ToSourceCode(),
                ReturnType = localFunctionSyntax.ReturnType.ToTypeReference(filePath),
                Parameters = localFunctionSyntax.ParameterList.ToParameters(filePath),
                TypeParameters = localFunctionSyntax.TypeParameterList.ToTypeParameters(localFunctionSyntax.ConstraintClauses, filePath),
                Modifiers = localFunctionSyntax.Modifiers.ToModifiers(),
                Accessibility = Accessibility.NotApplicable,
                Attributes = localFunctionSyntax.AttributeLists.ToAttributes(filePath),
                Documentation = localFunctionSyntax.ToDocumentation(),
                Body = body.Text,
                StatementsAsText = body.StatementsAsText,
                LineStatements = body.LineStatements,

                // A nested local function is reported once, by the enclosing member.
                LocalFunctions = ImmutableList<LocalFunction>.Empty,
                Invocations = body.Invocations,
                LocalVariables = body.LocalVariables,
                ObjectCreations = body.ObjectCreations,
                StringLiterals = body.StringLiterals,
                MemberAccesses = body.MemberAccesses,
                BodyStatements = body.BodyStatements,
                AllStatements = body.AllStatements,
                SwitchExpressions = body.SwitchExpressions,
                Lambdas = body.Lambdas,
                Awaits = body.Awaits,
                ExpressionBody = body.ExpressionBody,
                IsExpressionBodied = body.IsExpressionBodied,
                IsIterator = body.IsIterator,
                SourceCode = localFunctionSyntax.ToSourceCode(),
                FilePath = filePath,
                DeclarationNode = localFunctionSyntax,
                Location = localFunctionSyntax.ToCodeLocation(filePath)
            };
        }

        internal static ImmutableList<LocalFunction> ToLocalFunctions(this ImmutableList<LocalFunctionStatementSyntax> localFunctionSyntaxes,
                                                                      string filePath)
        {
            Throw.IfNull(localFunctionSyntaxes);

            return localFunctionSyntaxes.Select(l => l.ToLocalFunction(filePath)).ToImmutableList();
        }
    }
}
