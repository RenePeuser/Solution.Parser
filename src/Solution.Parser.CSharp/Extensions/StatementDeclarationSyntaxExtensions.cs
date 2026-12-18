using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace Solution.Parser.CSharp
{
    internal static class StatementSyntaxExtensions
    {
        /// <summary>
        /// The top level statements of the file, in source order. A file that declares types only has
        /// none; statements inside a member belong to that member.
        /// </summary>
        internal static TopLevelStatements? ToTopLevelStatements(this CompilationUnitSyntax root, string filePath)
        {
            var statements = root.Members.OfType<GlobalStatementSyntax>().Select(g => g.Statement).ToList();

            if (statements.Count == 0)
            {
                return null;
            }

            var body = statements.ToTopLevelBody(filePath);
            var span = TextSpan.FromBounds(statements[0].SpanStart, statements[^1].Span.End);
            var text = root.SyntaxTree.GetText().ToString(span);
            var modifiers = body.Awaits.IsEmpty ? ImmutableList.Create(Modifier.Static) : ImmutableList.Create(Modifier.Static, Modifier.Async);

            return new TopLevelStatements
                   {
                       Name = "Main",
                       FullyQualifiedName = "Program.Main",
                       Modifiers = modifiers,
                       Accessibility = Accessibility.Private,
                       Body = text,
                       Statements = statements.Select(s => s.ToSourceCode()).ToImmutableList(),
                       LineStatements = text.Split(['\r', '\n'], System.StringSplitOptions.RemoveEmptyEntries).Where(line => !string.IsNullOrWhiteSpace(line)).ToImmutableList(),
                       LocalFunctions = body.LocalFunctions,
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
                       SourceCode = text,
                       FilePath = filePath,
                       Location = root.SyntaxTree.ToCodeLocation(span, filePath)
                   };
        }
    }
}
