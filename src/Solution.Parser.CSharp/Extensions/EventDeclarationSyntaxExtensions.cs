using System.Collections.Immutable;
using System.Linq;
using Argument.Check;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Solution.Parser.CSharp
{
    internal static class EventDeclarationSyntaxExtensions
    {
        internal static Event ToEvent(this EventDeclarationSyntax eventDeclarationSyntax,
                                      string filePath)
        {
            Throw.IfNull(eventDeclarationSyntax);

            var name = eventDeclarationSyntax.Identifier.ValueText;
            var accessors = eventDeclarationSyntax.AccessorList?.Accessors ?? default;

            return new Event
            {
                Name = name,
                FullyQualifiedName = eventDeclarationSyntax.BuildFullyQualifiedName(name),
                Type = eventDeclarationSyntax.Type.ToSourceCode(),
                TypeReference = eventDeclarationSyntax.Type.ToTypeReference(filePath),
                Modifiers = eventDeclarationSyntax.Modifiers.ToModifiers(),
                Accessibility = eventDeclarationSyntax.Modifiers.ToAccessibility(eventDeclarationSyntax),
                Attributes = eventDeclarationSyntax.AttributeLists.ToAttributes(filePath),
                Documentation = eventDeclarationSyntax.ToDocumentation(),
                ExplicitInterfaceSpecifier = eventDeclarationSyntax.ExplicitInterfaceSpecifier?.Name.ToSourceCode(),
                HasAdd = accessors.Any(a => a.IsKind(SyntaxKind.AddAccessorDeclaration)),
                HasRemove = accessors.Any(a => a.IsKind(SyntaxKind.RemoveAccessorDeclaration)),
                Add = eventDeclarationSyntax.AccessorList.Find(SyntaxKind.AddAccessorDeclaration, filePath),
                Remove = eventDeclarationSyntax.AccessorList.Find(SyntaxKind.RemoveAccessorDeclaration, filePath),
                SourceCode = eventDeclarationSyntax.ToSourceCode(),
                FilePath = filePath,
                DeclarationNode = eventDeclarationSyntax,
                Location = eventDeclarationSyntax.ToCodeLocation(filePath)
            };
        }

        internal static ImmutableList<Event> ToEvents(this ImmutableList<EventDeclarationSyntax> eventDeclarationSyntaxes,
                                                      string filePath)
        {
            return eventDeclarationSyntaxes.Select(item => item.ToEvent(filePath)).ToImmutableList();
        }
    }
}
