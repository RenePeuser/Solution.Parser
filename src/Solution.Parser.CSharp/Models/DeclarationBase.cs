using System.Diagnostics;

namespace Solution.Parser.CSharp
{
    /// <summary>
    /// Everything the parser reports about a declaration, regardless of its kind.
    /// </summary>
    /// <remarks>
    /// The declaration models use init properties rather than positional parameters on purpose. They
    /// carry a long tail of same typed members, and positional construction is what previously let the
    /// syntax tree and the fully qualified name be passed in swapped order without the compiler
    /// noticing.
    /// </remarks>
    [DebuggerDisplay("{Name}")]
    public abstract record DeclarationBase : CodeElement
    {
        /// <summary>The declared name, without any qualifier.</summary>
        public required string Name { get; init; }

        /// <summary>Namespace, enclosing types and name, separated by dots.</summary>
        public required string FullyQualifiedName { get; init; }

        /// <summary>
        /// The name as written in the declaration, with its own location: <c>UsersEndpoint</c> in
        /// <c>public class UsersEndpoint : IEndpoint</c>, <c>MapGet</c> in <c>app.MapGet("/", ...)</c>. Point a
        /// finding about the name here rather than at the whole declaration.
        /// </summary>
        public CodePart Identifier => Spans?.Identifier(FilePath) ?? new CodePart
        {
            SourceCode = Name,
            FilePath = FilePath,
            Location = Location
        };

        private Unequated<DeclarationSpans> _spans;

        /// <summary>Where header and identifier sit, null for an element built without its syntax.</summary>
        private protected DeclarationSpans? Spans => _spans.Value;

        /// <summary>The node the element is declared by; header and identifier are cut out of it on first use.</summary>
        internal Microsoft.CodeAnalysis.SyntaxNode DeclarationNode
        {
            init => _spans.Value = DeclarationSpans.Of(value);
        }
    }
}
