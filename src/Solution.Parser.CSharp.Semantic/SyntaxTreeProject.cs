using Solution.Parser.Project;

namespace Solution.Parser.CSharp
{
    /// <summary>The project a C# file belongs to, for a tree of a parsed solution or project.</summary>
    public static class SyntaxTreeProject
    {
        extension(CSharpSyntaxTree tree)
        {
            /// <summary>
            /// The project whose code the file is, with everything it knows: <c>tree.Project?.Name</c>,
            /// <c>tree.Project?.IsTrue(MsBuildNames.Property.IsPackable)</c>, its directory. A rule asks the
            /// project rather than cutting it out of the file path. A file linked into two projects belongs
            /// to the first; null for a tree that was not handed out by a solution or project, such as one of
            /// <c>CSharpSyntaxTree.Parse(path)</c> or <c>CodeBase.FromSources</c>.
            /// </summary>
            /// <example>
            /// <code>
            /// from tree in solution.ProductionTrees
            /// where tree.Project?.Name.EndsWith(".Contracts", StringComparison.Ordinal) == true
            /// from @class in tree.Classes
            /// select @class
            /// </code>
            /// </example>
            public ProjectFile? Project => CodeBase.ProjectOf(tree);
        }
    }
}
