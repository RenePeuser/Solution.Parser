# Solution.Parser reference

API cheat sheet first, then a cookbook of rules. In the cookbook `trees` is `solution.ProductionTrees` and every query
ends in `findings.ShouldBeEmpty("...")`. Back to [SKILL.md](SKILL.md).

## Solution, projects, files

```csharp
SolutionFile.Find("MySolution.sln")            // exactly that file
SolutionFile.Find("MySolution")                // sln or slnx, slnx wins when both exist
SolutionFile.Find("X.sln", startDirectory: new DirectoryInfo(@"D:\repo"))
SolutionFile.Find("X.sln", ParseMode.WithSymbols)   // or ParseMode.SyntaxOnly (default on first use)
SolutionFile.Parse(path)                       // path already known
// every file type parses with a static Parse(path | FileInfo):
// SolutionFile, ProjectFile, CSharpSyntaxTree, XamlSyntaxTree, NuspecFile

solution.Projects / ProductionProjects / UnitTestProjects
solution.Project("My.Sample")                  // an unknown name lists the ones there are
solution.AllTrees / ProductionTrees / UnitTestTrees      // parsed once, cached
project.Trees / Name / Path / FileInfo / PackageReferences   // Include and Version
project.SourceFiles.GetCSharpFiles() / GetXamlFiles()
solution.CompilationDiagnostics() / project.CompilationDiagnostics()   // WithSymbols: what the compiler could not resolve
```

### MSBuild and repository files

Read once with the solution, shared by every project. Nothing is evaluated.

```csharp
solution.Directory
solution.DirectoryBuildProps / DirectoryBuildTargets / DirectoryPackagesProps   // MsBuildFile, nearest upwards, or null
solution.DirectoryBuildFiles                   // every Directory.Build.* and Directory.Packages.props any project gets
solution.GlobalJson / EditorConfig / NuGetConfig   // FileInfo, nearest upwards

project.DirectoryBuildProps / DirectoryBuildTargets / DirectoryPackagesProps   // the one MSBuild imports for this project
project.MsBuildFile                            // the csproj with properties and items
project.MsBuildFiles                           // targets, csproj, props: the one that wins first
project.Property(MsBuildNames.Property.IsPackable)                 // value the project ends up with, plus DeclaredIn
project.IsTrue(MsBuildNames.Property.IsPackable)
project.DeclarationsOf(MsBuildNames.Property.Nullable)             // every unconditional declaration, winning one first
project.PackageVersionOf("Serilog")            // VersionOverride, Version, else Directory.Packages.props
project.Files("appsettings*.json")             // by name, build output excluded

file.Properties / Items                        // every declaration with Condition, IsConditional, Location
file.Property(MsBuildNames.Property.Nullable)                      // last unconditional one in this file
file.PackageReferences / PackageVersions / ProjectReferences / ItemsOf(MsBuildNames.Item.InternalsVisibleTo)
file.Property(MsBuildNames.Property.TargetFrameworks).Values       // a `;` separated value as a list
file.Imports                                   // Project, Condition, Sdk, ResolvedFile (null when it needs evaluation)
file.ImportedFiles                             // the resolved imports, read as MsBuildFile
```

### Names as constants

Never write the MSBuild names as strings in a rule: `MsBuildNames` has them as `const`, grouped like
`MediaTypeNames.Application.Json`. Every member still takes a plain string for a name not listed.

```csharp
MsBuildNames.File.DirectoryBuildProps / DirectoryBuildTargets / DirectoryPackagesProps / GlobalJson / NuGetConfig / EditorConfig
MsBuildNames.Element.PropertyGroup / ItemGroup / Import / Target ...
MsBuildNames.Attribute.Include / Update / Remove / Condition / Sdk ...
MsBuildNames.Item.PackageReference / PackageVersion / ProjectReference / Compile / InternalsVisibleTo ...
MsBuildNames.Property.TargetFramework / Nullable / ImplicitUsings / IsPackable / ManagePackageVersionsCentrally ...
MsBuildNames.Metadata.Version / VersionOverride / HintPath / Private ...

MsBuildFile.Find(MsBuildNames.File.DirectoryBuildProps, directory)
project.Property(MsBuildNames.Property.Nullable)
file.ItemsOf(MsBuildNames.Item.PackageReference)
item.MetadataOf(MsBuildNames.Metadata.Version)
```

A Directory.Build file that imports the one above (`GetPathOfFileAbove`) brings it along, as MSBuild does.

## C# model

One file is one `CSharpSyntaxTree`. A list of files has the same lists as one file.

```csharp
tree.Classes / Records / Structs / Interfaces / Enums      // every type, nested ones included
tree.Methods / Properties / Fields / Constructors
tree.MembersWithBody                           // methods, constructors, operators, accessors, local functions
tree.Invocations / LocalVariables / StringLiterals / ObjectCreations / MemberAccesses / Lambdas / AllExpressions
tree.TopLevelStatements / HasTopLevelStatements / Statements   // Program.cs style entry file
tree.Types                                     // file level only, holding their nested ones
tree.AllTypes()
tree.Declarations                              // every type and member, to reach every attribute
tree.MemberContaining(call) / TypeContaining(call)
tree.Comments / CommentsIn(@catch)
tree.NamedValues                               // parameters, fields, properties and locals with their types
tree.NamesOfType<HttpClient>()
tree.Diagnostics                               // what Roslyn reported while parsing
tree.PragmaWarnings                            // Action, Ids, Comment, Location, AppliesToAllWarnings
trees.TypesImplementing("IRule")               // through interfaces and base classes declared in the files
trees.WholeTypes                               // partial classes joined; type.Parts lists the files
```

A `partial` class written in several files is in `Classes` once per file. Use `trees.WholeTypes` for rules about the whole class.

### Types and members

```csharp
type.Methods / Properties / Fields / Indexers / Operators / Delegates / Finalizers   // declared directly in this type
type.NestedTypes / AllMethods() / DescendantTypes()
type.BaseTypes / Implements(name) / InheritsFrom(name) / InheritsFromAny(names)
type.Kind / TypeKind                           // TypeKind tells record from record struct
type.ExtensionBlocks / HasExtensionMembers     // C# 14 extension(...) blocks: Receiver, Methods, Properties
type.IsTestClass / method.IsTest               // MSTest, xUnit, NUnit
declaration.Location / FullyQualifiedName / Name / Namespace / SourceCode / Documentation / Accessibility / Modifiers
declaration.Attributes / HasAttribute("Obsolete") / Attribute("Obsolete") / HasAttribute<T>() / Attribute<T>()
declaration.TypeParameters                     // with constraints
declaration.Header                             // public sealed class Foo<T>: a CodePart with SourceCode and Location
namespace.Declaration                          // namespace Shop.Orders: type.Namespace.Declaration or tree.Namespace.Declaration, a CodePart
parameter.Header                               // DateTime created: without attributes and default value, a CodePart
method.Identifier                              // the name alone, a CodePart
method.IsAsync / IsExtension / IsInExtensionBlock / ExtensionReceiver
member.ReturnType / ReturnsTask / ReturnsVoid  // on every member with a body; TypeReference.None for constructors and accessors
method.Parameters / ReturnParameter
property.IsPositional                          // a positional record parameter, listed in Properties too
property.Accessors.Get / Set                   // bodies like a method: Invocations, AllStatements, Throws
field.IsReadOnly / InitializerExpression / parameter.IsOut / TypeReference
```

States on types and members: `IsPublic`, `IsInternal`, `IsPrivate`, `IsProtected`, `IsStatic`, `IsSealed`, `IsAbstract`,
`IsVirtual`, `IsOverride`, `IsPartial`, `IsNew`. `Implements<T>` throws when `T` is no interface; a closed generic is exact there.

### What a body holds

```csharp
member.Invocations / LocalVariables / ObjectCreations / StringLiterals / MemberAccesses / Lambdas / Awaits / SwitchExpressions
member.AllExpressions                          // every expression at any depth
member.BodyStatements                          // nested: an if holds its branches, a try its blocks
member.StatementsAsText                          // the statements as text, one string each (the old member.Statements is obsolete)
member.AllStatements                           // flat, any depth, lambdas included; local functions stay on their own
member.TryStatements / IfStatements / Returns / Throws / UsingStatements / LockStatements
member.SwitchStatements / SwitchExpressions
statement.Header                               // lock (_sync), switch (x), using (...), if (...), try: the head up to the body, a CodePart
switchExpression.Header                        // order.State switch
member.Loops / ForLoops / ForEachLoops / WhileLoops / DoWhileLoops
member.InvocationChains                        // fluent calls grouped; chain.Contains / After / First / Location
```

A statement answers the same questions as its member, for the code it spans: `loop.Loops`, `loop.Awaits`,
`ifStatement.Throws`, `tryStatement.Block.Invocations`, `tryStatement.Finally?.Invocations`. A catch does too for its
block (`@catch.Returns`, `@catch.Invocations`), a switch section for the code after its labels.

```csharp
tryStatement.Block / Catches / Finally / HasCatch / HasFinally
@catch.ExceptionType / Filter / VariableName / IsEmpty / CatchesAnyException / IsRethrowing / IsThrowing
ifStatement.Then / HasElse / ElseCount / ElseIfs / IsElseIf     // else-if chain counted once from its first if
statement.EndsWithJump                         // return, throw, break, continue or goto
statement.Invocations / Expressions
loop.IsFor / IsForEach / IsWhile / IsDoWhile / IsAwait / Kind
switchStatement.Subject / Sections / HasDefault; section.Labels (Value, WhenClause, TypedPattern)
switchExpression.Arms (Pattern, TypedPattern, WhenClause, Result) / HasDiscardArm
variable.Kind                                  // Declaration, UsingStatement, ForEach, Catch, Pattern, OutArgument, ...
variable.IsUsing / IsAwaitUsing / IsConst / IsVar / Initializer / Invocations
```

### Calls, expressions, patterns

```csharp
call.Name / Target / Arguments / NamedArgument("x") / Receiver / ReceiverName / Segment / TypeArgumentTypes
call.Calls<Thread>(nameof(Thread.Sleep))       // Thread., System.Threading.Thread. and global:: alike; no names: any method
call.CallsOnMemberOf(typeof(Console))          // Console.Out.WriteLine(x), Console.Error.Write(x): a call on a static member of the type
call.ArgumentList                              // "x, cancellationToken: token" as written, a CodePart; $"{call.ArgumentList}" writes the code
access.Is<DateTime>(nameof(DateTime.Now))      // a member read on the type, matched like Calls
tree.Project                                   // the ProjectFile the file belongs to (Semantic package): tree.Project?.Name, .IsTrue(...)
tree.Invocations.Named("AssertPostAsync")      // Named works on any declaration list

expression.Kind                                // ExpressionKind: StringLiteral, NullLiteral, InterpolatedString, Assignment, Throw, ...
expression.StringValue                         // text without quotes
expression.Left / Right / Operator / Name / Target / Arguments / Condition / WhenTrue / WhenFalse / Pattern
expression.Children / DescendantsAndSelf()
expression.ConstantValue                       // folds 1 << 4, 0x0C00 | 0x3000, "a" + "b"
expression.IsTypeNameOf<DateTime>()               // also System.DateTime and global::
expression.Is<DateTime>() / Type              // the type of the value, any expression: order.Created, a parameter, a call (WithSymbols)
expression.ValueExpression.TypeReference       // Foo in typeof(Foo)
literal.HasHoles / TextWithHoles()             // "v{}/users" for $"v{version}/users"
attribute.PositionalExpressions / NamedArguments[i].ValueExpression / TypeReference
attribute.ArgumentList                         // "1, 63, ErrorMessage = \"x\"" as written, a CodePart; $"[MaxCount({attribute.ArgumentList})]"

pattern.Kind                                   // Constant, Type, Declaration, Relational, Not, And, Or, Recursive, List ...
pattern.IsNull / IsNotNull / Properties / Positional   // Properties[0].Name "Customer.Age", .Pattern.Operator ">="
```

### TypeReference

```csharp
field.TypeReference.Is("ILogger")              // matches ILogger<MyService> too; String equals string; ? counts only when asked
creation.TypeReference.Is<HttpClient>()        // namespace checked, List<int> exact
method.ReturnType.UnwrapTask().IsCollection    // Task<List<Foo>> -> true
method.ReturnType.UnwrapTask().ElementType?.Name
property.TypeReference.TypeArguments           // each a TypeReference again
parameter.TypeReference.Mentions("DateTime")   // anywhere inside, List<DateTime?> included
TypeReference.Parse("Dictionary<string, int>")
type.IsVoid / IsTask / IsVar
type.IsImmutableCollection / IsReadOnlyCollection / IsMutableCollection   // exactly one of the three
type.IsImmutable                               // all the way down; own types count as NOT immutable
type.IsImmutableWith(t => knownImmutableNames.Contains(t.Name))
```

`Is` goes by the written name, so a class of your own named `List` counts as a collection.

## Symbols

```csharp
var solution = SolutionFile.Find("MySolution.sln", ParseMode.WithSymbols);

call.Resolution            // Resolved | Ambiguous | Unresolved
call.Method                // a Method record; for code of the solution the very record the tree holds
call.Method.FullyQualifiedName / IsExtension
call.Method.Origin         // Source | Package("Id", "Version") | Framework
call.BoundArguments        // every parameter with what is passed for it, in parameter order
call.ArgumentFor("writeResponse").Expression   // by position or by name alike
call.ArgumentFor("writeResponse").IsExplicit   // false when left out and the default applies
call.ArgumentFor("writeResponse").Is(true)     // literal, const or default value alike
call.Passes("writeResponse", true)             // the same in one go; false for an unresolved call
call.Candidates            // competing overloads of an ambiguous call
call.Roslyn                // node, semantic model, symbol and operation, for anything not covered
```

`using static` and aliases are resolved. For code in memory: `CodeBase.FromSource(code).WithSymbols()`.
`ParseMode.SyntaxOnly` throws on a symbol access instead of guessing, so the cost of a rule stays visible.

## XAML

```csharp
var tree = XamlSyntaxTree.Parse(@"D:\repo\src\MainWindow.xaml");   // or xamlContent.ParseXaml(path) from memory
tree.FullyQualifiedName / Root / Diagnostics    // Root: Window, UserControl, Page, Application, ResourceDictionaryRoot, ControlRoot
tree.AllElements() / AllStyles() / AllTemplates() / AllBindings() / AllMarkupExtensions()
tree.FindByName("Save") / FindByKey("OkButton") / OfTypeName("Button")
element.Children       // written directly inside; <Grid.RowDefinitions> is a property, not a child
element.Properties / Resources / Content / Parent / Location / Ancestors()
element["Grid.Row"]    // attached property by the name it is written with

var binding = textBlock["Text"]?.PropertyValue as Binding;
binding.Path?.ValueText / Converter / RelativeSource?.AncestorType / StringFormat?.ValueText
```

Markup extensions (`Binding`, `MultiBinding`, `StaticResource`, `DynamicResource`, `TemplateBinding`, `RelativeSource`,
`XTypeMarkupExtension`, `XStaticMarkupExtension`, `NullExtension`) derive from `MarkupExtension`; an unknown one keeps name
and arguments. A value is markup only if it starts with an unescaped `{` followed by a name.

## Cookbook

### Time and async

```csharp
// Inject the clock: DateTime.Now cannot be tested
from member in trees.MembersWithBody
from access in member.MemberAccesses
where access.Is<DateTime>(nameof(DateTime.Now), nameof(DateTime.UtcNow), nameof(DateTime.Today))
select $"{access.Location}: inject TimeProvider instead of {access.SourceCode}";

// Thread.Sleep blocks a thread; await Task.Delay in members that are not async yet
from member in trees.MembersWithBody
where !member.IsAsync && !member.ReturnsTask
from call in member.Invocations
where call.Calls<Thread>(nameof(Thread.Sleep))
select $"{call.Location}: await Task.Delay({call.ArgumentList}, cancellationToken) instead";

// No async void, event handlers aside
from method in trees.Methods
where method.IsAsync && method.ReturnType.IsVoid
where !method.Parameters.LastOrDefault()?.TypeReference.Name.EndsWith("EventArgs", StringComparison.Ordinal) ?? true
select $"{method.Location}: {method.Name} is async void, return a Task";

// Awaitable methods end in Async
from method in trees.Methods
where method.ReturnType.IsTask && !method.Name.EndsWith("Async", StringComparison.Ordinal)
select $"{method.Location}: {method.Name} returns {method.ReturnType.Name}, call it {method.Name}Async";
```

### Logging and HTTP

```csharp
// Structured logging: a template, not an interpolated string
from call in trees.Invocations
where call.Name.StartsWith("Log", StringComparison.Ordinal) && call.Arguments.Any(a => a.Kind == ExpressionKind.InterpolatedString)
select $"{call.Location}: {call.Name} with an interpolated string loses the structure, pass a template";

// No new HttpClient(), it exhausts sockets
from member in trees.MembersWithBody
from creation in member.ObjectCreations
where creation.TypeName == "HttpClient"
select $"{creation.Location}: use IHttpClientFactory instead of new HttpClient()";

// Every minimal API endpoint requires authorization
from method in trees.Methods
from chain in method.InvocationChains
where chain.Contains("MapGet") && !chain.After("MapGet").Any(c => c.Name == "RequireAuthorization")
select $"{chain.Location}: {chain.First.Arguments[0].StringValue} is not protected";

// Calls on an HttpClient, wherever the client comes from
from tree in trees
let clients = tree.NamesOfType<HttpClient>()
from call in tree.Invocations
where clients.Contains(call.ReceiverName ?? "") && call.Name == "GetAsync"
select $"{call.Segment.Location}: use the typed client";
```

### Models

```csharp
// Records hold no mutable collections, positional properties included
from record in trees.Records
from property in record.Properties
where property.TypeReference.IsMutableCollection
select $"{property.Location}: {record.Name}.{property.Name} is a {property.TypeReference.Name}, use an immutable collection";

// Records are immutable all the way down (own records you vouch for)
var immutableRecords = trees.Records.Select(r => r.Name).ToHashSet();
from type in trees.Records
from property in type.Properties
where !property.TypeReference.IsImmutableWith(t => immutableRecords.Contains(t.Name))
select $"{property.Location}: {type.Name}.{property.Name} can change";

// Getters do not throw, whether in a block or as => x ?? throw
from property in trees.Properties
let getter = property.Accessors.Get
where getter is not null
where getter.Throws.Any() || getter.AllExpressions.Any(e => e.Kind == ExpressionKind.Throw)
select $"{property.Location}: the getter of {property.Name} throws, make it a method";

// A partial class as a whole is not too big
from type in trees.WholeTypes
where type.Methods.Count > 20
select $"{type.Location}: {type.Name} has {type.Methods.Count} methods in {type.Parts.Count} files";
```

### Readability

```csharp
// Early exit instead of else-if ladders
from member in trees.MembersWithBody
from chain in member.IfStatements
where !chain.IsElseIf && chain.ElseCount > 2
select $"{chain.Location}: {member.Name} has an if with {chain.ElseCount} else, use early returns, a switch or a lookup";

// No else after a branch that returns, throws, breaks or continues
from member in trees.MembersWithBody
from statement in member.IfStatements
where statement.HasElse && statement.Then.EndsWithJump
select $"{statement.Location}: the if in {member.Name} returns, drop the else and go on after it";

// Null checks read as null checks: x is null, x is not null
from member in trees.MembersWithBody
from expression in member.AllExpressions
where (expression.Operator is "==" or "!=" && expression.Right?.Kind == ExpressionKind.NullLiteral)
   || expression.Pattern is { Kind: PatternKind.Recursive, IsNotNull: true }
select $"{expression.Location}: write {expression.SourceCode} as is null or is not null";

// A switch expression has a _ arm
from member in trees.MembersWithBody
from switchExpression in member.SwitchExpressions
where !switchExpression.HasDiscardArm
select $"{switchExpression.Location}: {member.Name} switches without a _ arm";

// Parameters are not reassigned
from method in trees.Methods
from assignment in method.AllExpressions
where assignment.Kind == ExpressionKind.Assignment
   && method.Parameters.Any(p => p.Name == assignment.Left?.Name)
select $"{assignment.Location}: do not assign to the parameter {assignment.Left!.Name}";

// Classic extension methods move into C# 14 extension blocks
from type in trees.AllTypes()
where type.HasExtensionMembers
from method in type.Methods
where method.IsExtension && !method.IsInExtensionBlock
select $"{method.Location}: move {method.Name} into an extension block";
```

### Code inside code

```csharp
// No loop inside a loop: use a lookup
from method in trees.Methods
from loop in method.Loops
from inner in loop.Loops
select $"{inner.Location}: {method.Name} runs a {inner.Kind} inside a {loop.Kind}, use a lookup";

// No save inside a loop
from member in trees.MembersWithBody
from loop in member.Loops
from call in loop.Invocations
where call.Name is "SaveChanges" or "SaveChangesAsync"
select $"{call.Location}: {member.Name} calls {call.Name} once per item, save after the loop";

// No await inside a foreach: start the tasks and await them together
from member in trees.MembersWithBody
from loop in member.ForEachLoops
from awaited in loop.Awaits
select $"{awaited.Location}: {member.Name} awaits one at a time, start the tasks and await Task.WhenAll";

// An empty catch swallows every exception
from member in trees.MembersWithBody
from tryStatement in member.TryStatements
from @catch in tryStatement.Catches
where @catch.CatchesAnyException && @catch.IsEmpty
select $"{@catch.Location}: an empty catch swallows every exception";

// The catch neither throws nor logs
from member in trees.MembersWithBody
from tryStatement in member.TryStatements
from @catch in tryStatement.Catches
where @catch.CatchesAnyException && !@catch.IsThrowing && !@catch.Invocations.Any(i => i.Name == "LogError")
select $"{@catch.Location}: the catch neither throws nor logs";

// throw; keeps the stack trace, throw ex; does not
from member in trees.MembersWithBody
from tryStatement in member.TryStatements
from @catch in tryStatement.Catches
from throwStatement in @catch.Throws
where @catch.VariableName is not null && throwStatement.Value?.Name == @catch.VariableName
select $"{throwStatement.Location}: {throwStatement.SourceCode} loses the stack trace, write throw;";
```

### Suppressions

```csharp
from pragma in trees.PragmaWarnings
where pragma.Action == PragmaWarningAction.Disable
where string.IsNullOrWhiteSpace(pragma.Comment) || pragma.Ids.Contains("CA2007")
select $"{pragma.Location}: suppression without a reason, or of CA2007";
```

### With symbols (`ParseMode.WithSymbols`)

```csharp
// No Thread.Sleep, however it is written (using static and aliases included)
from call in trees.Invocations
where call.Method?.FullyQualifiedName == "System.Threading.Thread.Sleep"
select $"{call.Location}: Thread.Sleep blocks a thread, await Task.Delay instead";

// Tests do not ask for the response to be written
from call in solution.UnitTestTrees.Invocations.Named("AssertPostAsync")
where call.Passes("writeResponse", true)
select $"{call.Location}: writeResponse is true";
```

### Projects and MSBuild files

```csharp
// A csproj must not repeat what the Directory.Build.props already says
from project in solution.Projects
from property in project.MsBuildFile.Properties
where !property.IsConditional
let central = project.DirectoryBuildProps?.Property(property.Name)
where central?.Value == property.Value
select $"{property.Location}: {property.Name} repeats {central.Location}";

// Every package version in the Directory.Packages.props is used
from version in solution.DirectoryPackagesProps?.PackageVersions ?? []
where !solution.Projects.Any(p => p.MsBuildFiles.Any(f => f.PackageReferences.Any(r => r.Identity == version.Identity)))
select $"{version.Location}: {version.Identity} is not used";
```

Run each rule once against a deliberately broken snippet parsed from memory (`CodeBase.FromSource(...)`,
`xamlContent.ParseXaml(path)`), because a rule that never fails proves nothing.

## A base class for a rule suite

```csharp
[TestClass]
public abstract class CodeRuleBase
{
    protected static SolutionFile Solution { get; private set; } = null!;

    [AssemblyInitialize]
    public static void Init(TestContext _) => Solution = SolutionFile.Find("MySolution.sln");
}

[TestClass]
public class Records : CodeRuleBase
{
    [TestMethod]
    public void Record_Properties_Have_To_Be_Immutable()
    {
        var findings = from tree in Solution.ProductionTrees
                       from record in tree.Records
                       from property in record.Properties
                       where !property.IsReadOnly
                       select $"{property.Location}: {record.FullyQualifiedName}.{property.Name} should be {{ get; init; }}";

        findings.ShouldBeEmpty("Record properties must be immutable");
    }
}
```
