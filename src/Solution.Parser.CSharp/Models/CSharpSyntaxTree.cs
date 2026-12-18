using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Argument.Check;

namespace Solution.Parser.CSharp
{
    /// <summary>
    /// One parsed C# file, read the way you read the file: <see cref="Classes"/>, <see cref="Records"/>,
    /// <see cref="Methods"/>, <see cref="Properties"/> and the other lists hold everything the file
    /// declares, nested types included. <see cref="Types"/> is the structure as written: the types at
    /// file level, each holding its nested types.
    /// </summary>
    [DebuggerDisplay("{FileName}")]
    public record CSharpSyntaxTree
    {
        /// <summary>Reads and parses the C# file at <paramref name="path"/>.</summary>
        public static CSharpSyntaxTree Parse(string path)
        {
            Throw.IfNullOrWhiteSpace(path);

            return Parse(new FileInfo(path));
        }

        /// <summary>Reads and parses the given C# file.</summary>
        public static CSharpSyntaxTree Parse(FileInfo fileInfo)
        {
            return CSharpParser.Parse(fileInfo);
        }

        public required Namespace Namespace { get; init; }

        public required string FileName { get; init; }

        public ImmutableList<Using> Usings { get; init; } = ImmutableList<Using>.Empty;

        /// <summary>
        /// The types declared at file level, in source order, regardless of kind; each holds its nested
        /// types in <see cref="TypeDeclaration.NestedTypes"/>. For every type of the file at any depth use
        /// <see cref="Classes"/>, <see cref="Records"/> and the like, or <c>AllTypes()</c>.
        /// </summary>
        public ImmutableList<TypeDeclaration> Types { get; init; } = ImmutableList<TypeDeclaration>.Empty;

        public ImmutableList<Delegate> Delegates { get; init; } = ImmutableList<Delegate>.Empty;

        /// <summary>The top level statements of the file, empty unless it is the program entry file.</summary>
        public ImmutableList<Statement> Statements { get; init; } = ImmutableList<Statement>.Empty;

        /// <summary>
        /// The top level statements as the member the compiler makes of them, with every list a method body
        /// has; null unless the file is the program entry file. It is part of <see cref="MembersWithBody"/>.
        /// </summary>
        public TopLevelStatements? TopLevelStatements { get; init; }

        /// <summary>True for the program entry file written with top level statements, whatever the file is called.</summary>
        public bool HasTopLevelStatements => TopLevelStatements is not null;

        /// <summary>Initializers, parameter defaults and attribute arguments: the code of the file that sits in no body.</summary>
        internal InitializerCode InitializerCode { get; init; } = InitializerCode.Empty;

        /// <summary>Assembly and module level attributes, as in <c>[assembly: InternalsVisibleTo(...)]</c>.</summary>
        public ImmutableList<Attribute> AssemblyAttributes { get; init; } = ImmutableList<Attribute>.Empty;

        /// <summary>What Roslyn reported while parsing, see <see cref="ParseDiagnostic"/>.</summary>
        public ImmutableList<ParseDiagnostic> Diagnostics { get; init; } = ImmutableList<ParseDiagnostic>.Empty;

        /// <summary>
        /// Every <c>#pragma warning disable</c> and <c>#pragma warning restore</c> of the file in source
        /// order, those inside types and method bodies included, see <see cref="PragmaWarning"/>.
        /// </summary>
        public ImmutableList<PragmaWarning> PragmaWarnings { get; init; } = ImmutableList<PragmaWarning>.Empty;

        /// <summary>The source of the whole file.</summary>
        public required string SourceCode { get; init; }

        /// <summary>Every namespace declared in the file. A file may hold more than one.</summary>
        public ImmutableList<Namespace> Namespaces { get; init; } = ImmutableList<Namespace>.Empty;

        /// <summary>Every class of the file, nested ones included, in source order. A <c>record class</c> is in <see cref="Records"/>.</summary>
        /// <example>
        /// <code>
        /// from @class in tree.Classes
        /// from method in @class.Methods
        /// from loop in method.Loops
        /// select loop.Location
        /// </code>
        /// </example>
        public ImmutableList<Class> Classes => Views.Classes;

        /// <summary>Every record of the file, <c>record struct</c> and nested ones included.</summary>
        public ImmutableList<Record> Records => Views.Records;

        /// <summary>Every interface of the file, nested ones included.</summary>
        public ImmutableList<Interface> Interfaces => Views.Interfaces;

        /// <summary>Every enum of the file, nested ones included.</summary>
        public ImmutableList<Enum> Enums => Views.Enums;

        /// <summary>Every struct of the file, nested ones included. A <c>record struct</c> is in <see cref="Records"/>.</summary>
        public ImmutableList<Struct> Structs => Views.Structs;

        /// <summary>Every method of every type in the file, those of nested types and extension blocks included.</summary>
        public ImmutableList<Method> Methods => Views.Methods;

        /// <summary>Every property of every type in the file, positional ones and those of nested types and extension blocks included.</summary>
        public ImmutableList<Property> Properties => Views.Properties;

        /// <summary>Every field of every type in the file, those of nested types included.</summary>
        public ImmutableList<Field> Fields => Views.Fields;

        /// <summary>Every constructor of every type in the file, primary constructors and those of nested types included.</summary>
        public ImmutableList<Constructor> Constructors => Views.Constructors;

        /// <summary>
        /// Everything in the file that can hold code: methods, constructors, operators, finalizers, the
        /// accessors of properties, indexers and events, and the local functions inside them. The
        /// starting point for a rule about what happens inside a body, whatever kind of member it is.
        /// </summary>
        public ImmutableList<MemberWithBody> MembersWithBody => Views.MembersWithBody;

        /// <summary>
        /// Every method call in the file, in source order: in every member, local function and the top level
        /// statements, and in the code outside bodies, as in <c>private readonly HttpClient _client = factory.CreateClient();</c>.
        /// </summary>
        public ImmutableList<Invocation> Invocations => Views.Invocations;

        /// <summary>Every local variable in the file, in every member, local function and the top level statements.</summary>
        public ImmutableList<LocalVariable> LocalVariables => Views.LocalVariables;

        /// <summary>Every <c>new Foo()</c> and <c>new()</c> of the file, in source order, those in initializers and attribute arguments included.</summary>
        public ImmutableList<ObjectCreation> ObjectCreations => Views.ObjectCreations;

        /// <summary>
        /// Every string of the file, plain, verbatim, raw and interpolated, in source order: in bodies, in
        /// field and property initializers, in parameter defaults and in attribute arguments.
        /// </summary>
        public ImmutableList<StringLiteral> StringLiterals => Views.StringLiterals;

        /// <summary>Every <c>Target.Name</c> of the file, as in <c>DateTime.Now</c>, in source order, those outside bodies included.</summary>
        public ImmutableList<MemberAccess> MemberAccesses => Views.MemberAccesses;

        /// <summary>Every lambda and anonymous method of the file, those in initializers included.</summary>
        public ImmutableList<Lambda> Lambdas => Views.Lambdas;

        /// <summary>
        /// Every expression of the file at any depth: those of every body (see <see cref="MemberWithBody.AllExpressions"/>)
        /// and those outside bodies, initializers, parameter defaults and attribute arguments.
        /// </summary>
        public ImmutableList<Expression> AllExpressions => Views.AllExpressions;

        /// <summary>
        /// Every declaration of the file that can carry attributes and modifiers, in source order: types,
        /// methods, constructors, properties, fields, events, indexers, operators, finalizers and delegates.
        /// </summary>
        /// <example>
        /// <code>
        /// from declaration in tree.Declarations
        /// from attribute in declaration.Attributes
        /// where attribute.Name == "Obsolete"
        /// select attribute.Location
        /// </code>
        /// </example>
        public ImmutableList<DeclarationWithModifiers> Declarations => Views.Declarations;

        /// <summary>
        /// Every comment of the file in source order, <c>//</c>, <c>/* */</c> and <c>///</c>, read on first use.
        /// See <see cref="CommentsIn"/> for those inside one element.
        /// </summary>
        public ImmutableList<Comment> Comments => Views.Comments;

        /// <summary>
        /// The comments inside <paramref name="element"/>: in a catch block, a method body, a statement. A comment
        /// on the line above a declaration is no part of it; ask <see cref="Comments"/> by line for that.
        /// </summary>
        public ImmutableList<Comment> CommentsIn(CodeElement element)
        {
            Throw.IfNull(element);

            var start = element.Location.SpanStart;
            var end = start + element.Location.SpanLength;

            return element.FilePath != FileName
                       ? ImmutableList<Comment>.Empty
                       : Comments.Where(c => c.Location.SpanStart >= start && c.Location.SpanStart + c.Location.SpanLength <= end).ToImmutableList();
        }

        /// <summary>
        /// Every name of the file that stands for a value of a declared type: the parameters of methods,
        /// constructors, primary constructors, local functions, indexers and lambdas, the fields, the properties
        /// and the local variables. A <c>var</c> keeps its <c>var</c>; what it holds needs symbols.
        /// </summary>
        public ImmutableList<NamedValue> NamedValues => Views.NamedValues;

        /// <summary>
        /// The names of the file that stand for a <typeparamref name="T"/>, as in <c>tree.NamesOfType&lt;HttpClient&gt;()</c>.
        /// Ask a call with <c>names.Contains(call.ReceiverName)</c> whether it is made on one of them.
        /// </summary>
        public ImmutableHashSet<string> NamesOfType<T>()
        {
            return NamedValues.Where(value => value.TypeReference.Is<T>()).Select(value => value.Name).ToImmutableHashSet(System.StringComparer.Ordinal);
        }

        /// <summary><see cref="NamesOfType{T}"/> by name, matching like <see cref="TypeReference.Is(string)"/>.</summary>
        public ImmutableHashSet<string> NamesOfType(string typeName)
        {
            Throw.IfNullOrWhiteSpace(typeName);

            return NamedValues.Where(value => value.TypeReference.Is(typeName)).Select(value => value.Name).ToImmutableHashSet(System.StringComparer.Ordinal);
        }

        /// <summary>
        /// The member whose code holds <paramref name="element"/>: the innermost method, accessor, local
        /// function or the top level statements around a call, a literal or a statement. Null when it sits in
        /// no body, in an initializer for one, or in another file.
        /// </summary>
        public MemberWithBody? MemberContaining(CodeElement element)
        {
            Throw.IfNull(element);

            return Innermost(MembersWithBody, element);
        }

        /// <summary>The innermost type around <paramref name="element"/>, nested types included; null at file level or in another file.</summary>
        public TypeDeclaration? TypeContaining(CodeElement element)
        {
            Throw.IfNull(element);

            return Innermost(AllTypesOfFile.Where(type => !ReferenceEquals(type, element)), element);
        }

        private T? Innermost<T>(IEnumerable<T> candidates,
                                CodeElement element)
            where T : CodeElement
        {
            if (element.FilePath != FileName)
            {
                return null;
            }

            var start = element.Location.SpanStart;
            var end = start + element.Location.SpanLength;

            return candidates.Where(c => !ReferenceEquals(c, element) && c.Location.SpanStart <= start && end <= c.Location.SpanStart + c.Location.SpanLength)
                             .MinBy(c => c.Location.SpanLength);
        }

        public bool HasParseErrors => Diagnostics.Any(d => d.IsError);

        /// <summary>Every type of the file at any depth, see <c>AllTypes()</c>.</summary>
        internal ImmutableList<TypeDeclaration> AllTypesOfFile => Views.Types;

        private Unequated<Cached<TreeViews>> _views;

        /// <summary>Built once per file on first use; a file is parsed once, so every rule after the first reads the lists for free.</summary>
        private TreeViews Views => Cache.For(ref _views, this, static tree => new TreeViews(tree));
    }

    /// <summary>The declarations of one file at any depth, each list built on first use and then kept.</summary>
    internal sealed class TreeViews(CSharpSyntaxTree tree)
    {
        internal ImmutableList<TypeDeclaration> Types => field ??= tree.Types.SelectMany(QueryExtensions.SelfAndDescendants).ToImmutableList();

        internal ImmutableList<Class> Classes => field ??= Types.OfType<Class>().ToImmutableList();

        internal ImmutableList<Record> Records => field ??= Types.OfType<Record>().ToImmutableList();

        internal ImmutableList<Interface> Interfaces => field ??= Types.OfType<Interface>().ToImmutableList();

        internal ImmutableList<Enum> Enums => field ??= Types.OfType<Enum>().ToImmutableList();

        internal ImmutableList<Struct> Structs => field ??= Types.OfType<Struct>().ToImmutableList();

        internal ImmutableList<Method> Methods => field ??= Types.SelectMany(QueryExtensions.MethodsOf).ToImmutableList();

        internal ImmutableList<Property> Properties => field ??= Types.SelectMany(QueryExtensions.PropertiesOf).ToImmutableList();

        internal ImmutableList<Field> Fields => field ??= Types.SelectMany(t => t.Fields).ToImmutableList();

        internal ImmutableList<Constructor> Constructors => field ??= Types.SelectMany(t => t.Constructors).ToImmutableList();

        internal ImmutableList<MemberWithBody> MembersWithBody => field ??= ProgramMembers().Concat(Types.SelectMany(QueryExtensions.AllMembersWithBody)).ToImmutableList();

        internal ImmutableList<Invocation> Invocations => field ??= InSourceOrder(MembersWithBody.SelectMany(m => m.Invocations), tree.InitializerCode.Invocations);

        internal ImmutableList<LocalVariable> LocalVariables => field ??= MembersWithBody.SelectMany(m => m.LocalVariables).ToImmutableList();

        internal ImmutableList<ObjectCreation> ObjectCreations => field ??= InSourceOrder(MembersWithBody.SelectMany(m => m.ObjectCreations), tree.InitializerCode.ObjectCreations);

        internal ImmutableList<StringLiteral> StringLiterals => field ??= InSourceOrder(MembersWithBody.SelectMany(m => m.StringLiterals), tree.InitializerCode.StringLiterals);

        internal ImmutableList<MemberAccess> MemberAccesses => field ??= InSourceOrder(MembersWithBody.SelectMany(m => m.MemberAccesses), tree.InitializerCode.MemberAccesses);

        internal ImmutableList<Lambda> Lambdas => field ??= InSourceOrder(MembersWithBody.SelectMany(m => m.Lambdas), tree.InitializerCode.Lambdas);

        internal ImmutableList<Expression> AllExpressions => field ??= MembersWithBody.SelectMany(m => m.AllExpressions).Concat(tree.InitializerCode.Expressions).ToImmutableList();

        internal ImmutableList<DeclarationWithModifiers> Declarations => field ??= Types.SelectMany(DeclarationsOf)
                                                                                        .Concat(tree.Delegates)
                                                                                        .Distinct()
                                                                                        .OrderBy(d => d.Location.SpanStart)
                                                                                        .ToImmutableList();

        internal ImmutableList<Comment> Comments => field ??= Comment.Of(tree.SourceCode, tree.FileName);

        internal ImmutableList<NamedValue> NamedValues => field ??= CollectNamedValues().ToImmutableList();

        private IEnumerable<NamedValue> CollectNamedValues()
        {
            var parameters = MembersWithBody.SelectMany(m => m.Parameters)
                                            .Concat(Types.SelectMany(t => t.Parameters))
                                            .Concat(Types.SelectMany(t => t.Indexers).SelectMany(i => i.Parameters))
                                            .Concat(Lambdas.SelectMany(l => l.Parameters))
                                            .Where(p => p.Name.Length > 0)
                                            .Select(p => new NamedValue(p.Name, p.TypeReference, NamedValueKind.Parameter,
                                                                        p));

            return parameters.Concat(Fields.Select(f => new NamedValue(f.Name, f.TypeReference, NamedValueKind.Field,
                                                                       f)))
                             .Concat(Properties.Select(p => new NamedValue(p.Name, p.TypeReference, NamedValueKind.Property,
                                                                           p)))
                             .Concat(LocalVariables.Select(v => new NamedValue(v.Name, v.TypeReference, NamedValueKind.LocalVariable,
                                                                               v)))
                             .Distinct();
        }

        private IEnumerable<MemberWithBody> ProgramMembers()
        {
            return tree.TopLevelStatements is { } program ? program.LocalFunctions.Prepend<MemberWithBody>(program) : [];
        }

        private static IEnumerable<DeclarationWithModifiers> DeclarationsOf(TypeDeclaration type)
        {
            return
            [
                type,
                .. type.Constructors.Where(c => !c.IsPrimary),
                .. type.Fields,
                .. type.Properties,
                .. type.Methods,
                .. type.Events,
                .. type.EventFields,
                .. type.Indexers,
                .. type.Operators,
                .. type.Finalizers,
                .. type.Delegates,
                .. type.ExtensionBlocks.SelectMany(b => b.Methods),
                .. type.ExtensionBlocks.SelectMany(b => b.Properties),
                .. type.ExtensionBlocks.SelectMany(b => b.Operators)
            ];
        }

        /// <summary>The members' elements merged with those outside bodies, by position in the file.</summary>
        private static ImmutableList<T> InSourceOrder<T>(IEnumerable<T> inBodies,
                                                         ImmutableList<T> outsideBodies)
            where T : CodeElement
        {
            return outsideBodies.IsEmpty
                       ? inBodies.ToImmutableList()
                       : inBodies.Concat(outsideBodies).OrderBy(e => e.Location.SpanStart).ToImmutableList();
        }
    }
}
