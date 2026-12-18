using System;
using System.Collections.Immutable;
using System.Linq;
using Argument.Check;
using Microsoft.CodeAnalysis;
using Solution.Parser.Project;
using Solution.Parser.Sln;

namespace Solution.Parser.CSharp
{
    /// <summary>
    /// The code behind a solution, in two modes:
    /// <list type="bullet">
    /// <item><see cref="ParseMode.SyntaxOnly"/>: syntax trees only, exactly what <c>CSharpSyntaxTree.Parse(path)</c> gives, but
    /// parsed once and cached.</item>
    /// <item><c>.WithSymbols()</c> adds <see cref="ParseMode.WithSymbols"/> on top: <c>call.Method</c>,
    /// <c>call.ArgumentFor("writeResponse")</c> and the like answer from a Roslyn compilation per
    /// project, built the first time a symbol of that project is asked for.</item>
    /// </list>
    /// For a solution there is nothing to open: <c>SolutionFile.Parse(path, ParseMode.WithSymbols)</c>
    /// and the members of <see cref="SolutionCode"/> run on this. Opened directly it is only for code in
    /// memory, see <see cref="FromSources"/>.
    /// </summary>
    /// <remarks>
    /// Both modes share the caches, so asking for symbols later never parses a file again. A symbol
    /// access without symbols throws instead of guessing, which keeps the cost of a rule visible.
    /// </remarks>
    public sealed class CodeBase
    {
        /// <summary>The code base each handed out tree belongs to, so a tree can answer which project it is in.</summary>
        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<CSharpSyntaxTree, CodeBase> TreeOwners = new();

        private readonly System.Collections.Concurrent.ConcurrentDictionary<string, ImmutableList<CSharpSyntaxTree>> _projectTrees = new(Workspace.PathComparer);

        private readonly ImmutableList<ProjectFile> _projectFiles;

        private CodeBase(Workspace workspace,
                         SolutionFile? solution,
                         bool hasSymbols,
                         ImmutableList<ProjectFile> projectFiles)
        {
            Workspace = workspace;
            Solution = solution;
            HasSymbols = hasSymbols;
            _projectFiles = projectFiles;
        }

        /// <summary>The parsed solution, null for a single project or code given with <see cref="FromSources"/>.</summary>
        internal SolutionFile? Solution { get; }

        /// <summary>True after <see cref="WithSymbols"/>.</summary>
        public bool HasSymbols { get; }

        /// <summary>
        /// Every syntax tree of every project, a file linked into two projects once. Built once: a file is
        /// parsed once, and handing out the same list lets <c>trees.Methods</c> and the other lists of many
        /// files be built once as well, however often a rule suite asks for them.
        /// </summary>
        public ImmutableList<CSharpSyntaxTree> AllTrees => field ??= TreesOf(Workspace.Projects);

        internal ImmutableList<CSharpSyntaxTree> ProductionTrees => field ??= Solution is null ? AllTrees : Trees(Solution.ProductionProjects);

        internal ImmutableList<CSharpSyntaxTree> UnitTestTrees => field ??= Solution is null ? ImmutableList<CSharpSyntaxTree>.Empty : Trees(Solution.UnitTestProjects);

        internal Workspace Workspace { get; }

        internal static CodeBase Open(SolutionFile solution)
        {
            Throw.IfNull(solution);

            var projects = solution.Projects.Select(ProjectInput.From).ToImmutableList();

            return new CodeBase(new Workspace(projects, ImmutableDictionary<string, string>.Empty), solution, hasSymbols: false, solution.Projects);
        }

        /// <summary>One project on its own, for a project that was not parsed as part of a solution.</summary>
        internal static CodeBase Open(ProjectFile project)
        {
            Throw.IfNull(project);

            return new CodeBase(new Workspace(ImmutableList.Create(ProjectInput.From(project)), ImmutableDictionary<string, string>.Empty), solution: null, hasSymbols: false, [project]);
        }

        /// <summary>
        /// Code given in memory, compiled as one project against the running runtime. Meant for tests
        /// and for trying a rule out; the file names only have to be unique.
        /// </summary>
        public static CodeBase FromSources(params (string FileName, string Code)[] sources)
        {
            Throw.IfNull(sources);

            if (sources.Length == 0)
            {
                throw new ArgumentException("Give at least one source file.", nameof(sources));
            }

            var files = sources.ToImmutableDictionary(s => s.FileName, s => s.Code, Workspace.PathComparer);
            var project = ProjectInput.InMemory("InMemory", files.Keys.ToImmutableList(), ImmutableList<string>.Empty);

            return new CodeBase(new Workspace(ImmutableList.Create(project), files), solution: null, hasSymbols: false, ImmutableList<ProjectFile>.Empty);
        }

        /// <summary>
        /// A single file of code in memory, see <see cref="FromSources"/>; <c>CodeBase.FromSource(code).WithSymbols()</c>
        /// is the shortest way to try a rule out.
        /// </summary>
        public static CodeBase FromSource(string code)
        {
            Throw.IfNull(code);

            return FromSources(("Source.cs", code));
        }

        /// <summary>
        /// The same code base with symbols. Nothing is compiled yet; each project is compiled the first
        /// time one of its symbols is asked for.
        /// </summary>
        public CodeBase WithSymbols()
        {
            if (HasSymbols)
            {
                return this;
            }

            Workspace.EnableSymbols();

            return new CodeBase(Workspace, Solution, hasSymbols: true, _projectFiles);
        }

        internal ImmutableList<CSharpSyntaxTree> Trees(ProjectFile project)
        {
            Throw.IfNull(project);

            // The same list for the same project, so the lists of its files are built once, see AllTrees.
            return _projectTrees.GetOrAdd(project.Path, _ => Trees([project]));
        }

        internal ImmutableList<CSharpSyntaxTree> Trees(ImmutableList<ProjectFile> projects)
        {
            Throw.IfNull(projects);

            var keys = projects.Select(p => p.Path).ToImmutableHashSet(Workspace.PathComparer);

            return TreesOf(Workspace.Projects.Where(p => keys.Contains(p.Key)));
        }

        /// <summary>
        /// What the compiler reports for the project. Errors here mean symbols may be missing, for
        /// example because the solution was not restored; a rule can assert on that before trusting
        /// <c>Unresolved</c>.
        /// </summary>
        internal ImmutableList<ParseDiagnostic> CompilationDiagnostics(ProjectFile project)
        {
            Throw.IfNull(project);

            return Diagnostics(project.Path);
        }

        /// <summary>What the compiler reports for every project.</summary>
        public ImmutableList<ParseDiagnostic> CompilationDiagnostics()
        {
            if (!HasSymbols)
            {
                throw SymbolsNotLoaded.Exception("CompilationDiagnostics()");
            }

            // Building is cheap and one project waits for the ones it references, so that stays in
            // order; binding every method body is what costs, and the compilations share nothing there.
            foreach (var project in Workspace.Projects)
            {
                Workspace.Compilation(project.Key);
            }

            return Workspace.Projects
                             .SelectInOrder(p => Diagnostics(p.Key))
                             .SelectMany(d => d)
                             .ToImmutableList();
        }

        private ImmutableList<ParseDiagnostic> Diagnostics(string projectKey)
        {
            if (!HasSymbols)
            {
                throw SymbolsNotLoaded.Exception("CompilationDiagnostics()");
            }

            return Workspace.Compilation(projectKey)
                             .Compilation
                             .GetDiagnostics()
                             .Where(d => d.Severity >= DiagnosticSeverity.Warning)
                             .Select(ToParseDiagnostic)
                             .ToImmutableList();
        }

        private ImmutableList<CSharpSyntaxTree> TreesOf(System.Collections.Generic.IEnumerable<ProjectInput> projects)
        {
            var trees = Workspace.Models(projects.SelectMany(p => p.SourceFiles).Distinct(Workspace.PathComparer));

            foreach (var tree in trees)
            {
                TreeOwners.AddOrUpdate(tree, this);
            }

            return trees;
        }

        /// <summary>The project a tree handed out by a code base belongs to, see <see cref="SyntaxTreeProject"/>.</summary>
        internal static ProjectFile? ProjectOf(CSharpSyntaxTree tree)
        {
            return TreeOwners.TryGetValue(tree, out var code) && code.ProjectsByFile.TryGetValue(tree.FileName, out var project) ? project : null;
        }

        /// <summary>Each source file with the project that holds it; a file linked into two projects goes with the first.</summary>
        private ImmutableDictionary<string, ProjectFile> ProjectsByFile => field ??= IndexProjectsByFile();

        private ImmutableDictionary<string, ProjectFile> IndexProjectsByFile()
        {
            var byFile = ImmutableDictionary.CreateBuilder<string, ProjectFile>(Workspace.PathComparer);

            foreach (var project in _projectFiles)
            {
                var input = Workspace.Projects.FirstOrDefault(p => Workspace.PathComparer.Equals(p.Key, project.Path));

                foreach (var file in input?.SourceFiles ?? [])
                {
                    if (!byFile.ContainsKey(file))
                    {
                        byFile.Add(file, project);
                    }
                }
            }

            return byFile.ToImmutable();
        }

        private static ParseDiagnostic ToParseDiagnostic(Diagnostic diagnostic)
        {
            var span = diagnostic.Location.GetLineSpan();

            var location = diagnostic.Location.IsInSource
                               ? new CodeLocation(span.Path,
                                                  span.StartLinePosition.Line + 1,
                                                  span.StartLinePosition.Character + 1,
                                                  span.EndLinePosition.Line + 1,
                                                  span.EndLinePosition.Character + 1,
                                                  diagnostic.Location.SourceSpan.Start,
                                                  diagnostic.Location.SourceSpan.Length)
                               : CodeLocation.None;

            return new ParseDiagnostic(diagnostic.Id, diagnostic.Severity, diagnostic.GetMessage(),
                                       location);
        }
    }

    internal static class SymbolsNotLoaded
    {
        internal static InvalidOperationException Exception(string member)
        {
            return new InvalidOperationException($"Symbols are not loaded, so '{member}' cannot be answered. "
                                                 + "Parse the solution with SolutionFile.Parse(path, ParseMode.WithSymbols), or use "
                                                 + "CodeBase.FromSource(code).WithSymbols() for code in memory, to resolve symbols; "
                                                 + "ParseMode.SyntaxOnly only knows the syntax.");
        }
    }
}
