using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Runtime.CompilerServices;
using Argument.Check;

namespace Solution.Parser.CSharp
{
    /// <summary>
    /// Many files read like one: <c>solution.ProductionTrees.Classes</c> is every class of the
    /// production code, <c>.Methods</c> every method, nested types included, the same lists a single
    /// file has.
    /// </summary>
    /// <example>
    /// <code>
    /// var trees = solution.ProductionTrees;
    ///
    /// from method in trees.Methods
    /// from loop in method.Loops
    /// from inner in loop.Loops
    /// select $"{inner.Location}: {method.Name} nests loops";
    /// </code>
    /// </example>
    public static class SyntaxTreeListExtensions
    {
        // Keyed by the list itself: an immutable list never changes, so what was found in it stays true.
        private static readonly ConditionalWeakTable<ImmutableList<CSharpSyntaxTree>, TreeListViews> Views = new();

        extension(IEnumerable<CSharpSyntaxTree> trees)
        {
            /// <summary>Every class of the files, nested ones included. A <c>record class</c> is in <c>Records</c>.</summary>
            public ImmutableList<Class> Classes => ViewsOf(trees).Classes;

            /// <summary>Every record of the files, <c>record struct</c> and nested ones included.</summary>
            public ImmutableList<Record> Records => ViewsOf(trees).Records;

            /// <summary>Every interface of the files, nested ones included.</summary>
            public ImmutableList<Interface> Interfaces => ViewsOf(trees).Interfaces;

            /// <summary>Every enum of the files, nested ones included.</summary>
            public ImmutableList<Enum> Enums => ViewsOf(trees).Enums;

            /// <summary>Every struct of the files, nested ones included. A <c>record struct</c> is in <c>Records</c>.</summary>
            public ImmutableList<Struct> Structs => ViewsOf(trees).Structs;

            /// <summary>Every method of every type in the files, those of nested types and extension blocks included.</summary>
            public ImmutableList<Method> Methods => ViewsOf(trees).Methods;

            /// <summary>Every property of every type in the files, positional ones and those of nested types and extension blocks included.</summary>
            public ImmutableList<Property> Properties => ViewsOf(trees).Properties;

            /// <summary>Every field of every type in the files, those of nested types included.</summary>
            public ImmutableList<Field> Fields => ViewsOf(trees).Fields;

            /// <summary>Every constructor of every type in the files, primary constructors and those of nested types included.</summary>
            public ImmutableList<Constructor> Constructors => ViewsOf(trees).Constructors;

            /// <summary>
            /// Everything in the files that can hold code: methods, constructors, operators, finalizers,
            /// accessors and the local functions inside them. The starting point for a rule about what
            /// happens inside a body, whatever kind of member it is.
            /// </summary>
            public ImmutableList<MemberWithBody> MembersWithBody => ViewsOf(trees).MembersWithBody;

            /// <summary>Every method call in the files: in every member, local function and top level statement, and outside bodies, in initializers.</summary>
            public ImmutableList<Invocation> Invocations => ViewsOf(trees).Invocations;

            /// <summary>Every local variable in the files, in every member, local function and top level statement.</summary>
            public ImmutableList<LocalVariable> LocalVariables => ViewsOf(trees).LocalVariables;

            /// <summary>Every <c>new Foo()</c> and <c>new()</c> of the files, those in initializers and attribute arguments included.</summary>
            public ImmutableList<ObjectCreation> ObjectCreations => ViewsOf(trees).ObjectCreations;

            /// <summary>Every string of the files: in bodies, initializers, parameter defaults and attribute arguments.</summary>
            public ImmutableList<StringLiteral> StringLiterals => ViewsOf(trees).StringLiterals;

            /// <summary>Every <c>Target.Name</c> of the files, as in <c>DateTime.Now</c>, those outside bodies included.</summary>
            public ImmutableList<MemberAccess> MemberAccesses => ViewsOf(trees).MemberAccesses;

            /// <summary>Every lambda and anonymous method of the files, those in initializers included.</summary>
            public ImmutableList<Lambda> Lambdas => ViewsOf(trees).Lambdas;

            /// <summary>Every expression of the files at any depth, in bodies and outside them.</summary>
            public ImmutableList<Expression> AllExpressions => ViewsOf(trees).AllExpressions;

            /// <summary>Every declaration of the files that can carry attributes and modifiers: types, members and delegates.</summary>
            public ImmutableList<DeclarationWithModifiers> Declarations => ViewsOf(trees).Declarations;

            /// <summary>Every name of the files that stands for a value of a declared type: parameters, fields, properties and locals.</summary>
            public ImmutableList<NamedValue> NamedValues => ViewsOf(trees).NamedValues;

            /// <summary>The top level statements of the files, one per program entry file.</summary>
            public ImmutableList<TopLevelStatements> TopLevelStatements => ViewsOf(trees).TopLevelStatements;

            /// <summary>
            /// Every type of the files whose base list leads to <paramref name="typeName"/>, directly or through
            /// types declared in the files: a class implementing <c>IRecordsRule</c> where
            /// <c>interface IRecordsRule : IRule</c>, a class deriving from a base class that implements it.
            /// Interfaces that extend it are part of the list; filter by <c>Kind</c> for one kind only.
            /// </summary>
            public ImmutableList<TypeDeclaration> TypesImplementing(string typeName)
            {
                Throw.IfNullOrWhiteSpace(typeName);

                var types = trees.AllTypes();
                var names = new HashSet<string>(StringComparer.Ordinal) { typeName };
                var found = new List<TypeDeclaration>();

                for (var added = true; added;)
                {
                    var next = types.Where(type => !found.Contains(type) && type.InheritsFromAny(names)).ToList();

                    found.AddRange(next);
                    names.UnionWith(next.Select(type => type.Name));
                    added = next.Count > 0;
                }

                return types.Where(found.Contains).ToImmutableList();
            }

            /// <summary><c>TypesImplementing(string)</c> with the type as a type argument, as in <c>trees.TypesImplementing&lt;IRule&gt;()</c>.</summary>
            public ImmutableList<TypeDeclaration> TypesImplementing<T>()
            {
                return trees.TypesImplementing(typeof(T).IsGenericType ? typeof(T).Name[..typeof(T).Name.IndexOf('`')] : typeof(T).Name);
            }

            /// <summary>The member whose code holds <paramref name="element"/>, found in the file the element comes from; see <c>CSharpSyntaxTree.MemberContaining</c>.</summary>
            public MemberWithBody? MemberContaining(CodeElement element) => ViewsOf(trees).TreeOf(element)?.MemberContaining(element);

            /// <summary>The innermost type around <paramref name="element"/>, found in the file the element comes from.</summary>
            public TypeDeclaration? TypeContaining(CodeElement element) => ViewsOf(trees).TreeOf(element)?.TypeContaining(element);

            /// <summary>Every <c>#pragma warning disable</c> and <c>restore</c> of the files, in file and source order.</summary>
            public ImmutableList<PragmaWarning> PragmaWarnings => ViewsOf(trees).PragmaWarnings;

            /// <summary>
            /// Every type of the files as the compiler sees it: the parts of a <c>partial</c> type, written in
            /// several files, joined into one. <c>Classes</c> and the like list each part on its own.
            /// </summary>
            /// <example>
            /// <code>
            /// from type in trees.WholeTypes
            /// where type.Methods.Count > 20
            /// select $"{type.Location}: {type.Name} has {type.Methods.Count} methods";
            /// </code>
            /// </example>
            public ImmutableList<WholeType> WholeTypes => ViewsOf(trees).WholeTypes;
        }

        private static TreeListViews ViewsOf(IEnumerable<CSharpSyntaxTree> trees)
        {
            Throw.IfNull(trees);

            // Anything but an immutable list may change between two calls, so it is not remembered.
            return trees is ImmutableList<CSharpSyntaxTree> list
                       ? Views.GetValue(list, static l => new TreeListViews(l))
                       : new TreeListViews(trees.ToImmutableList());
        }
    }

    /// <summary>The lists of several files joined, each built on first use out of the lists every file keeps.</summary>
    internal sealed class TreeListViews(ImmutableList<CSharpSyntaxTree> trees)
    {
        internal ImmutableList<Class> Classes => field ??= trees.SelectMany(t => t.Classes).ToImmutableList();

        internal ImmutableList<Record> Records => field ??= trees.SelectMany(t => t.Records).ToImmutableList();

        internal ImmutableList<Interface> Interfaces => field ??= trees.SelectMany(t => t.Interfaces).ToImmutableList();

        internal ImmutableList<Enum> Enums => field ??= trees.SelectMany(t => t.Enums).ToImmutableList();

        internal ImmutableList<Struct> Structs => field ??= trees.SelectMany(t => t.Structs).ToImmutableList();

        internal ImmutableList<Method> Methods => field ??= trees.SelectMany(t => t.Methods).ToImmutableList();

        internal ImmutableList<Property> Properties => field ??= trees.SelectMany(t => t.Properties).ToImmutableList();

        internal ImmutableList<Field> Fields => field ??= trees.SelectMany(t => t.Fields).ToImmutableList();

        internal ImmutableList<Constructor> Constructors => field ??= trees.SelectMany(t => t.Constructors).ToImmutableList();

        internal ImmutableList<MemberWithBody> MembersWithBody => field ??= trees.SelectMany(t => t.MembersWithBody).ToImmutableList();

        internal ImmutableList<Invocation> Invocations => field ??= trees.SelectMany(t => t.Invocations).ToImmutableList();

        internal ImmutableList<LocalVariable> LocalVariables => field ??= trees.SelectMany(t => t.LocalVariables).ToImmutableList();

        internal ImmutableList<ObjectCreation> ObjectCreations => field ??= trees.SelectMany(t => t.ObjectCreations).ToImmutableList();

        internal ImmutableList<StringLiteral> StringLiterals => field ??= trees.SelectMany(t => t.StringLiterals).ToImmutableList();

        internal ImmutableList<MemberAccess> MemberAccesses => field ??= trees.SelectMany(t => t.MemberAccesses).ToImmutableList();

        internal ImmutableList<Lambda> Lambdas => field ??= trees.SelectMany(t => t.Lambdas).ToImmutableList();

        internal ImmutableList<Expression> AllExpressions => field ??= trees.SelectMany(t => t.AllExpressions).ToImmutableList();

        internal ImmutableList<DeclarationWithModifiers> Declarations => field ??= trees.SelectMany(t => t.Declarations).ToImmutableList();

        internal ImmutableList<NamedValue> NamedValues => field ??= trees.SelectMany(t => t.NamedValues).ToImmutableList();

        internal ImmutableList<TopLevelStatements> TopLevelStatements => field ??= trees.Select(t => t.TopLevelStatements).OfType<TopLevelStatements>().ToImmutableList();

        private Dictionary<string, CSharpSyntaxTree> ByFile => field ??= trees.GroupBy(t => t.FileName, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        internal CSharpSyntaxTree? TreeOf(CodeElement element) => element is null ? null : ByFile.GetValueOrDefault(element.FilePath);

        internal ImmutableList<PragmaWarning> PragmaWarnings => field ??= trees.SelectMany(t => t.PragmaWarnings).ToImmutableList();

        internal ImmutableList<WholeType> WholeTypes => field ??= WholeType.Join(trees.SelectMany(t => t.AllTypesOfFile));
    }
}
