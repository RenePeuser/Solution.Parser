using System.Collections.Immutable;
using System.Diagnostics;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

namespace Solution.Parser.CSharp
{
    /// <summary>
    /// A comment as written, <c>// ...</c>, <c>/* ... */</c> or a <c>///</c> documentation comment, with its
    /// text and where it sits. <see cref="CodeElement.SourceCode"/> keeps the markers, <see cref="Text"/> drops them.
    /// </summary>
    /// <example>
    /// <code>
    /// from tryStatement in method.TryStatements
    /// from @catch in tryStatement.Catches
    /// where @catch.IsEmpty &amp;&amp; tree.CommentsIn(@catch).IsEmpty
    /// select $"{@catch.Location}: an empty catch needs a comment why";
    /// </code>
    /// </example>
    [DebuggerDisplay("{SourceCode}")]
    public sealed record Comment : CodeElement
    {
        public required CommentKind Kind { get; init; }

        /// <summary>The words of the comment without <c>//</c>, <c>/*</c>, <c>*/</c> or <c>///</c>, trimmed.</summary>
        public required string Text { get; init; }

        /// <summary>True for <c>// TODO ...</c>, <c>// FIXME ...</c> and <c>// HACK ...</c>, in any casing.</summary>
        public bool IsTodo => Text.StartsWith("TODO", System.StringComparison.OrdinalIgnoreCase)
                              || Text.StartsWith("FIXME", System.StringComparison.OrdinalIgnoreCase)
                              || Text.StartsWith("HACK", System.StringComparison.OrdinalIgnoreCase);

        /// <summary>The comments of a file, read from its text on first use; tokenizing is far cheaper than parsing.</summary>
        internal static ImmutableList<Comment> Of(string sourceCode,
                                                  string filePath)
        {
            var text = SourceText.From(sourceCode);

            return SyntaxFactory.ParseTokens(sourceCode)
                                .SelectMany(token => token.LeadingTrivia.Concat(token.TrailingTrivia))
                                .Select(trivia => ToComment(trivia, text, filePath))
                                .OfType<Comment>()
                                .ToImmutableList();
        }

        private static Comment? ToComment(SyntaxTrivia trivia,
                                          SourceText text,
                                          string filePath)
        {
            var kind = trivia.Kind() switch
            {
                SyntaxKind.SingleLineCommentTrivia => CommentKind.SingleLine,
                SyntaxKind.MultiLineCommentTrivia => CommentKind.MultiLine,
                SyntaxKind.SingleLineDocumentationCommentTrivia or SyntaxKind.MultiLineDocumentationCommentTrivia => CommentKind.Documentation,
                _ => (CommentKind?)null
            };

            if (kind is null)
            {
                return null;
            }

            var span = trivia.Span;
            var written = text.ToString(span);
            var part = CodePart.Of(text, span, filePath);

            return new Comment
            {
                Kind = kind.Value,
                Text = TextOf(written, kind.Value),
                Slice = new SourceSlice(text, span),
                FilePath = filePath,
                Location = part.Location
            };
        }

        private static string TextOf(string written,
                                     CommentKind kind)
        {
            var lines = written.ReplaceLineEndings("\n").Split('\n').Select(line => line.Trim());

            var stripped = kind switch
            {
                CommentKind.SingleLine => lines.Select(line => line.StartsWith("//", System.StringComparison.Ordinal) ? line[2..] : line),
                CommentKind.MultiLine => lines.Select(line => line.Replace("/*", string.Empty, System.StringComparison.Ordinal)
                                                                  .Replace("*/", string.Empty, System.StringComparison.Ordinal)
                                                                  .TrimStart('*')),
                _ => lines.Select(line => line.TrimStart('/').Replace("/**", string.Empty, System.StringComparison.Ordinal).Replace("*/", string.Empty, System.StringComparison.Ordinal))
            };

            return string.Join("\n", stripped.Select(line => line.Trim()).Where(line => line.Length > 0));
        }
    }

    public enum CommentKind
    {
        /// <summary><c>// ...</c></summary>
        SingleLine,

        /// <summary><c>/* ... */</c></summary>
        MultiLine,

        /// <summary><c>/// ...</c> or <c>/** ... */</c></summary>
        Documentation
    }
}
