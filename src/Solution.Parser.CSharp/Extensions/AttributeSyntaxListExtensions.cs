using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Solution.Parser.CSharp
{
    internal static class AttributeSyntaxListExtensions
    {
        internal static ImmutableList<Attribute> ToAttributes(this SyntaxList<AttributeListSyntax> attributeLists,
                                                              string filePath)
        {
            return attributeLists.SelectMany(list => list.Attributes.Select(a => a.ToAttribute(list, filePath))).ToImmutableList();
        }

        private static Attribute ToAttribute(this AttributeSyntax attribute,
                                             AttributeListSyntax list,
                                             string filePath)
        {
            var arguments = attribute.ArgumentList?.Arguments ?? default;
            var name = attribute.Name.ToSourceCode();

            var positionalSyntax = arguments.Where(a => a.NameEquals is null && a.NameColon is null).ToList();
            var positional = positionalSyntax.Select(a => a.Expression.ToSourceCode()).ToImmutableList();

            var named = arguments.Where(a => a.NameEquals is not null || a.NameColon is not null)
                                 .Select(a => new AttributeArgument(a.NameEquals?.Name.Identifier.ValueText ??
                                                                    a.NameColon?.Name.Identifier.ValueText ??
                                                                    string.Empty,
                                                                    a.Expression.ToSourceCode())
                                 { ValueExpression = a.Expression.ToExpression(filePath) })
                                 .ToImmutableList();

            return new Attribute
            {
                Name = name,
                FullyQualifiedName = attribute.BuildFullyQualifiedName(name),
                Arguments = arguments.Select(a => a.ToSourceCode()).ToImmutableList(),
                PositionalArguments = positional,
                PositionalExpressions = positionalSyntax.Select(a => a.Expression.ToExpression(filePath)).ToImmutableList(),
                NamedArguments = named,
                Target = list.Target?.Identifier.ValueText,
                TypeReference = attribute.Name.ToTypeReference(filePath),
                SourceCode = attribute.ToSourceCode(),
                FilePath = filePath,
                DeclarationNode = attribute,
                Location = attribute.ToCodeLocation(filePath)
            };
        }
    }
}
