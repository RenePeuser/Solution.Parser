using System.Diagnostics;
using Microsoft.CodeAnalysis;

namespace Solution.Parser.CSharp
{
    /// <summary>
    /// Where a declaration sits in its file. Lines and columns are one based, matching what an editor
    /// shows. <see cref="ToString"/> renders the MSBuild style form, which test runners and IDEs turn
    /// into a clickable link, so a failing code rule can point straight at the offending line.
    /// </summary>
    [DebuggerDisplay("{ToString(),nq}")]
    public record CodeLocation(string FilePath,
                               int StartLine,
                               int StartColumn,
                               int EndLine,
                               int EndColumn,
                               int SpanStart,
                               int SpanLength)
    {
        public static CodeLocation None { get; } = new(string.Empty, 0, 0,
                                                       0, 0, 0,
                                                       0);

        public int LineCount => EndLine - StartLine + 1;

        /// <summary>
        /// True when <paramref name="other"/> lies within this location of the same file, the location itself
        /// included: a call inside a method, a statement inside a loop. A location compares by value, so two
        /// elements at the same place are equal without going through <see cref="ToString"/>.
        /// </summary>
        public bool Contains(CodeLocation other)
        {
            Argument.Check.Throw.IfNull(other);

            return FilePath == other.FilePath && SpanStart <= other.SpanStart && other.SpanStart + other.SpanLength <= SpanStart + SpanLength;
        }

        public override string ToString()
        {
            return $"{FilePath}({StartLine},{StartColumn})";
        }
    }

    internal static class CodeLocationExtensions
    {
        internal static CodeLocation ToCodeLocation(this SyntaxNode node,
                                                    string filePath)
        {
            // Straight from the tree: node.GetLocation() allocates a Location only to ask the tree.
            var span = node.SyntaxTree.GetLineSpan(node.Span).Span;

            return new CodeLocation(filePath,
                                    span.Start.Line + 1,
                                    span.Start.Character + 1,
                                    span.End.Line + 1,
                                    span.End.Character + 1,
                                    node.Span.Start,
                                    node.Span.Length);
        }

        /// <summary>For a part of a node that is no node of its own, like <c>var item</c> in a foreach.</summary>
        internal static CodeLocation ToCodeLocation(this SyntaxTree tree,
                                                    Microsoft.CodeAnalysis.Text.TextSpan span,
                                                    string filePath)
        {
            var lineSpan = tree.GetLineSpan(span).Span;

            return new CodeLocation(filePath,
                                    lineSpan.Start.Line + 1,
                                    lineSpan.Start.Character + 1,
                                    lineSpan.End.Line + 1,
                                    lineSpan.End.Character + 1,
                                    span.Start,
                                    span.Length);
        }

        /// <summary>For a declaration whose name is a token rather than a node, like the variable of a foreach.</summary>
        internal static CodeLocation ToCodeLocation(this SyntaxToken token,
                                                    string filePath)
        {
            var span = token.SyntaxTree!.GetLineSpan(token.Span).Span;

            return new CodeLocation(filePath,
                                    span.Start.Line + 1,
                                    span.Start.Character + 1,
                                    span.End.Line + 1,
                                    span.End.Character + 1,
                                    token.Span.Start,
                                    token.Span.Length);
        }
    }
}
