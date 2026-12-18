using System.Diagnostics;
using Microsoft.CodeAnalysis.Text;

namespace Solution.Parser.CSharp
{
    /// <summary>A namespace by its name. Two namespaces are equal when their names are, wherever they are declared.</summary>
    [DebuggerDisplay("{Name}")]
    public record Namespace(string Name)
    {
        private Unequated<NamespaceSite> _site;

        /// <summary>
        /// The declaration <c>namespace Shop.Orders</c> as written, without its body or the semicolon of a file scoped
        /// one, with its own location. For a namespace nested in another it is the innermost declaration, and empty for
        /// code that sits in no namespace. Point a finding about the namespace here rather than at a type in it.
        /// </summary>
        public CodePart Declaration => _site.Value is { } site
                                           ? CodePart.Of(site.Text, site.Span, site.FilePath)
                                           : new CodePart { SourceCode = string.Empty, FilePath = string.Empty };

        /// <summary>Where the declaration sits, set by the parser.</summary>
        internal NamespaceSite DeclaredAt
        {
            init => _site.Value = value;
        }
    }

    /// <summary>Where a <c>namespace X</c> declaration sits in the text of its file.</summary>
    internal sealed record NamespaceSite(SourceText Text,
                                         TextSpan Span,
                                         string FilePath)
    {
        internal static NamespaceSite Of(Microsoft.CodeAnalysis.CSharp.Syntax.BaseNamespaceDeclarationSyntax declaration,
                                         string filePath)
        {
            return new NamespaceSite(declaration.SyntaxTree.GetText(),
                                     TextSpan.FromBounds(declaration.NamespaceKeyword.SpanStart, declaration.Name.Span.End),
                                     filePath);
        }
    }
}
