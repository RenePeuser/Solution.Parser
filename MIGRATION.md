# Migrating to Solution.Parser 6.3

6.3 adds three things and keeps every API of 6.2. The only name that moves is `member.Statements`, which was
the statements as text and is now `member.StatementsAsText`; the old name still compiles and is marked obsolete.

## For the AI assistant doing this migration

- Nothing has to change to compile. Replace hand written helpers with the shortcuts of 6.3.2 and 6.3.3, and read
  `member.Statements` as 6.3.1 says.
- `member.Statements` is the **text** of the statements, not the typed ones: a rule that meant the typed statements
  has been reading strings. They are `member.BodyStatements` (nested) and `member.AllStatements` (flat).

## 6.3.1 `member.StatementsAsText` instead of `member.Statements`

`method.Statements` was a list of strings while the typed statements are `BodyStatements`, so the obvious name gave
the wrong thing. The text is now `StatementsAsText`; `Statements` stays as an `[Obsolete]` alias (so does
`StatementTexts`, the name 6.3.0 shipped for a moment).

| 6.2 | 6.3 |
|---|---|
| `method.Statements` for the text | `method.StatementsAsText` |
| `method.Statements` meant as typed statements | `method.BodyStatements` |

## 6.3.2 The namespace declaration as a part

`type.Namespace.Declaration` and `tree.Namespace.Declaration` are `CodePart`s: `namespace Shop.Orders` with its own
`SourceCode` and `Location`, without the body or the semicolon of a file scoped namespace. For a namespace nested in
another it is the innermost declaration; code in no namespace has an empty one. It replaces a regex over the source
that searched for `namespace X`. Two `Namespace` values are still equal when their names are.

## 6.3.3 A call on a static member of a type

`call.CallsOnMemberOf(typeof(Console))` is true for `Console.Out.WriteLine(x)` and `Console.Error.Write(x)`, written
with or without `System.` and `global::`; names narrow it like in `Calls`. `call.Calls(typeof(Console))` stays for a
call on the type itself, `Console.WriteLine(x)`. A call on a variable that holds `Console.Out` needs symbols.

# Migrating to Solution.Parser 6.2

6.2 adds features and keeps every API of 6.1. The parser reads the MSBuild and repository files around the
projects, gives parts of a declaration their own location, and lets the file wide lists see all code of a
file. Coming from 6.0 or older, do the 6.1 migration further down first.

## For the AI assistant doing this migration

- Nothing has to change to compile. Replace hand written helpers with the shortcuts of 6.2.2 to 6.2.4.
- 6.2.5: the package brings a skill for AI agents. Set `ClaudeSkillsRoot` once and ignore the copies, nothing else to do.
- One list sees more than before, see 6.2.1: `tree.Invocations` includes the top level statements and the
  code outside bodies. A rule that concatenated the top level calls itself now counts them twice.

## 6.2.1 The file wide lists hold all code of the file

`tree.Invocations` (and `trees.Invocations`) used to hold the calls of the type members only. Now they hold
every call of the file: those of the top level statements and those outside any body, in field and property
initializers, parameter defaults, attribute arguments and `base(...)` arguments. The same goes for the new
file wide `StringLiterals`, `ObjectCreations`, `MemberAccesses`, `Lambdas` and `AllExpressions`.

The top level statements are a member now, `tree.TopLevelStatements`, and part of `tree.MembersWithBody`.
`tree.Statements` stays as it was.

| 6.1 | 6.2 |
|---|---|
| `tree.Statements.SelectMany(s => s.Invocations).Concat(tree.Invocations)` | `tree.Invocations` |
| `tree.FileName.EndsWith("Program.cs")` to find the entry file | `tree.HasTopLevelStatements` |
| a Roslyn re-parse to get every string literal of a file | `tree.StringLiterals` |
| `(Owner, call)` tuples built by walking types and members | `tree.MemberContaining(call)`, `tree.TypeContaining(call)` |
| attributes collected from each kind of declaration | `from d in tree.Declarations from a in d.Attributes` |

A rule that concatenated the top level calls itself now sees them twice; drop the concatenation.

## 6.2.2 Parts of a declaration with their own location

`declaration.Header` (the signature of a method, `public sealed class Foo<T>` of a type, `public string Name`
of a property), `declaration.Identifier` (the name alone) and `call.Segment` (one call of a fluent chain,
`.Produces<T>(401)`) are `CodePart`s with `SourceCode` and `Location`. They replace span helpers that searched
the text of the element (`SourceCode.Split('\n')[0]`, regex over the source). `call.ReceiverName` replaces
`Target.Split('.').Last().TrimEnd('!', '?')`.

## 6.2.3 New shortcuts for what rule packs wrote by hand

Nothing changes in meaning; prefer these where the long form is spelled out.

| By hand | 6.2 |
|---|---|
| parameters, ctor parameters, primary ctor parameters, fields, properties and locals of a type, collected one by one | `tree.NamesOfType<HttpClient>()`, `tree.NamedValues` |
| `TypeReference.Parse(call.TypeArguments[0])` | `call.TypeArgumentTypes[0]` |
| `TypeReference.Parse(attribute.Name)` | `attribute.TypeReference` |
| `TypeReference.Parse(baseType.TypeName)` | `baseType.TypeReference` (was there before) |
| `IsType(target, "DateTime")` helpers, `System.` stripped by hand | `target.NamesType<DateTime>()` |
| folding `| & << ~` over literals on Roslyn | `expression.ConstantValue` |
| a Roslyn re-parse for `{ "k", v }` and `["k"] = v` in initializers | `ExpressionKind.ElementInitializer`, `ElementAccess` on the left of the assignment |
| `HasAttribute("TestClass") \|\| HasAttribute("TestMethod") ...` | `type.IsTestClass`, `method.IsTest` |
| a fix point loop over interfaces deriving from a rule interface | `trees.TypesImplementing("IRule")` |
| `BaseTypes.Any(b => set.Contains(...))` | `type.InheritsFromAny(set)` |
| `Block.SourceCode.Contains("//")` | `tree.CommentsIn(block)` |
| `Location.ToString()` as key, span arithmetic | `Location` itself (a value), `location.Contains(other)` |

## 6.2.4 MSBuild and repository files

The files around the projects come with the solution; nothing is evaluated, conditions are reported.

| By hand | 6.2 |
|---|---|
| `new FileInfo(Path.Combine(dir, "Directory.Packages.props"))` and `XDocument.Load` | `solution.DirectoryPackagesProps`, `project.DirectoryPackagesProps` |
| finding the nearest Directory.Build.props/.targets upwards | `project.DirectoryBuildProps`, `project.DirectoryBuildTargets` |
| the effective value of a property over targets, csproj and props | `project.Property("IsPackable")` with `Value` and `DeclaredIn`, `project.IsTrue(...)` |
| comparing a csproj element with the same one in the props | `project.DeclarationsOf("Nullable")` |
| the version of a package under central package management | `project.PackageVersionOf("Serilog")` |
| walking a project folder for `appsettings*.json`, skipping bin/obj | `project.Files("appsettings*.json")` |
| `global.json`, `.editorconfig`, `nuget.config` next to the solution | `solution.GlobalJson`, `solution.EditorConfig`, `solution.NuGetConfig` |

## 6.2.5 The package ships a skill for AI agents

The package carries the skill `solution-parser`: the rules that prevent most mistakes, the API cheat sheet and a
cookbook of ready rules. It always matches the package version you reference. On `dotnet build` it is copied to two
places, because the agents look in different ones:

| Folder | Read by |
|---|---|
| `.claude/skills/solution-parser/` | Claude Code, GitHub Copilot |
| `.agents/skills/solution-parser/` | Codex, GitHub Copilot |

Both are real copies of the same files. Nothing changes for code that does not use it, and nothing is copied
when no agent folder can be told.

| Setting | Default | Meaning |
|---|---|---|
| `ClaudeSkillsRoot` | the solution folder, only when a solution is built | the folder that holds `.claude/` and `.agents/`, usually the repository root |
| `ClaudeSkillsDir` | `$(ClaudeSkillsRoot).claude/skills/` | full target folder of the Claude copy |
| `AgentsSkillsDir` | `$(ClaudeSkillsRoot).agents/skills/` | full target folder of the second copy |
| `CopyAgentsSkills` | `true` | `false` skips the `.agents/skills` copy (Copilot lists a skill twice when both exist) |
| `CopyClaudeSkills` | `true` | `false` switches the whole copy off |

```xml
<!-- Directory.Build.props at the repository root -->
<PropertyGroup>
  <ClaudeSkillsRoot>$(MSBuildThisFileDirectory)</ClaudeSkillsRoot>
</PropertyGroup>
```

A single project built on its own (`dotnet build x.csproj`) has no solution folder: without `ClaudeSkillsRoot`
nothing is copied and the build says so in a message. The copies are build output, so ignore them:

```gitignore
.claude/skills/solution-parser/
.agents/skills/solution-parser/
```

A newer package version replaces the files; files it no longer contains are deleted on the next build. Removing
the package leaves the skill where it is, delete the folders by hand. Do not call a skill of your own `solution-parser`.


# Migrating to Solution.Parser 6.1

6.1 removes the guessing async helpers and the code generator leftovers, and lets rules see code they could not see before: accessor
bodies, extension blocks, expressions as trees and patterns. Coming from 5.x or older, do the 6.0
migration further down first.

## For the AI assistant doing this migration

- Replace the removed helpers with the table below. Pick per call site which question the rule asks:
  the `async` modifier or an awaitable return type. Do not replace one with the other blindly.
- Rules may report more findings afterwards, see 6.1.3 and 6.1.4. That is code they were blind to, not a
  regression; say which rules changed and by how much.
- A `tree.Classes.Single()` that throws now found a nested class next to the one it meant, see 6.1.4.
- Drop the parentheses from the state checks, see 6.1.5: `type.IsSealed()` becomes `type.IsSealed`. The
  compiler finds every call site; nothing changes in meaning.
- A finding on a field or a local variable now points at the whole declaration, see 6.1.6. A rule that worked
  around the old declarator location (own span helpers, a second parse) can drop the workaround.

## 6.1.1 Removed: `IsAsync()` and `UseCorrectAsyncNaming()`

`MethodExtensions` and `LocalFunctionExtensions` are gone. `method.IsAsync()` with parentheses guessed
from `ReturnParameter.Contains("Task")`, so it matched `TaskScheduler` and `ITaskItem`, while
`method.IsAsync` without them reads the modifier: one name, two answers.

| 6.0 | 6.1 |
|---|---|
| `method.IsAsync()`, meaning "has the `async` modifier" | `method.IsAsync` |
| `method.IsAsync()`, meaning "returns something awaitable" | `method.ReturnType.IsTask` (`Task`, `Task<T>`, `ValueTask`, `ValueTask<T>`) |
| `method.UseCorrectAsyncNaming()` | `method.Name.EndsWith("Async")` |
| the same on a `LocalFunction` | the same on a `LocalFunction` |

A typical naming rule reads `where method.ReturnType.IsTask && !method.Name.EndsWith("Async")`.

## 6.1.2 Removed: the code generator helpers

They generated code rather than parsed it, and nothing in the parser used them. Should a rule suite still
call one, copy the few lines it needs into the suite.

| 6.0 | 6.1 |
|---|---|
| `record.ToPropertyDeclaration()`, `record.Normalize()`, `record.ToImmutableListProperties()`, `RecordExtensions.ForbiddenListTypes` | gone; for the check behind `ForbiddenListTypes` use `property.TypeReference.IsMutableCollection` |
| `@class.BuildServiceRegistration(classes)` | gone |
| `services.AddCodeFormatter()`, `ICodeFormatter` | gone; `CSharpSyntaxTree.ParseText(code).GetRoot().NormalizeWhitespace().ToFullString()` formats code |
| `code.FormatSyntaxTree()`, `declaration.FormatSyntaxTree()` | the same |

## 6.1.3 Accessors with a body, expression trees, patterns


Constructing an `Accessor` yourself breaks the build: it was a positional record and is a
`MemberWithBody` now. Reading it is unchanged:
`Kind`, `Accessibility`, `IsAutoImplemented`, `IsExpressionBodied`, `Body` and `Location` keep their names.

Rules may report more than before, because they now see code they could not see:

- `MembersWithBody`, and with it `Invocations` and `LocalVariables` (see 6.1.4 for the names), include the accessors of
  properties, indexers and events, and the members of C# 14 extension blocks. A call in
  `get { return Load(); }` is found now.
- `Methods` and `Properties` include the members of extension blocks. An extension block used to
  show up as a nested class without a name in `NestedTypes`; it is in `ExtensionBlocks` now.
- A positional record reports its properties: `record Order(string Id, List<Line> Lines)` has `Id` and
  `Lines` in `Properties`, marked `IsPositional`, with `get; init;` (`get; set;` in a `record struct`
  that is not `readonly`). A property the record declares itself wins over its parameter. Rules over
  `Properties` see them now; `Parameters` still lists the parameters as before.
- New lists over several files: `trees.Methods`, `Properties`, `Fields`, `MembersWithBody` and the
  others of 6.1.4, next to the `AllTypes()` there was.
- New on `IfStatement`: `IsElseIf`, `ElseIfs` and `ElseCount`; on every statement `EndsWithJump`.
- New on `TypeReference`: `IsImmutableCollection`, `IsReadOnlyCollection`, `IsMutableCollection`,
  `IsImmutable` and `IsImmutableWith(...)`; a rule that kept its own list of immutable type names can use them.
- `parameter.Modifiers` holds `Modifier.This` for the receiver of a classic extension method; it
  was dropped before. `method.IsExtension`, `ExtensionReceiver` and `IsInExtensionBlock` are new.
- A local function or an attribute inside an accessor, an indexer or an event is named below them,
  as it always was below a property: `Shop.Cart.Total.get.Local`, `Shop.Cart.this[].Range`.

## 6.1.4 `tree.Classes` and its siblings hold nested types; read the code like code

This compiles unchanged and may report more. `tree.Classes`, `Records`, `Structs`, `Interfaces` and
`Enums` held only the types at file level since 5.0, so a class nested in another was missing from them
and a rule over `tree.Classes` silently skipped it. They hold every type of the file now, nested ones
included, the way a developer reads the file.

| 6.0 | 6.1 |
|---|---|
| `tree.Classes`, meaning the classes at file level | `tree.Types.OfType<Class>()`; `tree.Types` is still the file level |
| `tree.Classes`, meant as every class (and missing the nested ones) | `tree.Classes`, unchanged, now right |
| `tree.Classes.Single()` on a file with a nested class | throws now; pick the class by name, `tree.Classes.Single(c => c.Name == "Order")` |

Removed, because a property reads the same list the way the code reads: the `All...()` methods on a
file and on a list of files. The compiler finds every call; replace each with the property. What
`type.AllMethods()`, `type.AllProperties()`, `type.AllFields()` and `type.AllMembersWithBody()` do on a
type, this type and the types nested in it, has no property, so those stay, as does `AllTypes()`.

| Before | Now |
|---|---|
| `tree.AllMethods()`, `AllProperties()`, `AllFields()` (removed) | `tree.Methods`, `Properties`, `Fields` |
| `tree.AllMembersWithBody()`, `AllInvocations()`, `AllLocalVariables()` (removed) | `tree.MembersWithBody`, `Invocations`, `LocalVariables` |
| the same on `IEnumerable<CSharpSyntaxTree>`, as in `solution.ProductionTrees.AllMethods()` (removed) | `solution.ProductionTrees.Methods` |
| `tree.AllInvocations().Named("Send")` | `tree.Invocations.Named("Send")` |

New, and the way the README writes rules now:

| Before | Now |
|---|---|
| `trees.AllTypes().OfType<Record>()` | `trees.Records`, and so on for every kind |
| `trees.SelectMany(t => t.AllTypes()).SelectMany(t => t.Constructors)` | `trees.Constructors` |
| `method.Loops.Where(l => l.Kind == StatementKind.ForEach)` | `method.ForEachLoops`, also `ForLoops`, `WhileLoops`, `DoWhileLoops`; `loop.IsForEach` and the like |
| a loop inside a loop, an await in a loop, a throw in a catch: walked by hand | every statement, every catch and every switch section has the lists of its member: `loop.Loops`, `loop.Awaits`, `@catch.Throws`, `section.Invocations` |
| `method.AllStatements.OfType<LockStatement>()` | `method.LockStatements`, also on every statement, catch and section |
| `catchClause.Throws`, the `bool` | `@catch.IsThrowing`; `@catch.Throws` is the list of throw statements now, like `method.Throws` |
| `catchClause.CatchesAll` | `@catch.CatchesAnyException`: a bare `catch` or `catch (Exception)`, now only without a `when`, see below |
| `catchClause.CatchesAll` on `catch (Exception ex) when (...)`, meaning "the type is `Exception`" | `@catch.ExceptionType.Is("System.Exception")` |

`CatchesAnyException` is false for a catch with a `when`: only what passes the filter is caught, as in
`when (ex is not OperationCanceledException)` or the logging `when (Log(ex))`. A rule over it may report
fewer findings; those were catches that do not catch every exception.

A catch is part of its `try`, not a statement, so it is reached through the `try`, the way the code
reads: `from tryStatement in method.TryStatements from @catch in tryStatement.Catches`. There is no
list of catches on a member or a statement, as there is none of else branches or switch sections.

Every one of these lists is built on first use and kept, on the member, the statement and the file, so a
rule suite that walks a solution many times builds each list once. Measured on this repository's code,
parsed eight times over and asked 30 times by a few rules over every body: the rules ran six to eight
times faster, parsing took a few percent longer, and the kept lists cost about 8 % more memory.

A `partial` type written in several files is in `trees.Classes` once per part, as before. New,
`trees.WholeTypes` joins the parts of each partial type, for rules about the type as a whole:
`type.Parts`, `type.Methods` of every part, `type.Location` of the first. Only types declared `partial`
are joined, by kind, fully qualified name and number of type parameters.

The top level statements in `tree.Statements` answer the questions of 6.1.4 like any statement:
`statement.Loops`, `Awaits`, `ObjectCreations` and the rest. Their calls are unchanged.

`solution.AllTrees`, `ProductionTrees`, `UnitTestTrees` and `project.Trees` hand out the same list on
every call instead of a new one; a rule that compared two of them by reference sees them equal now.

`Solution.Parser.AspNet` looked up data types through `tree.Classes` and the like, so a nested data type
of a controller was not found since 5.0; it is found again.

## 6.1.5 Every state is a property

A state check is a question about the declaration, not an operation on it, so it reads like one:
`method.IsAsync`, `method.IsStatic`, `type.IsSealed`. It used to be a mix of properties and extension
methods, and the mix had a trap: `method.IsStatic()` compiled, `field.IsStatic()` did not, because `Field`
had a property of that name and a property hides an extension method.

The extension methods are gone; each is a property on `DeclarationWithModifiers` now, so every type,
member and accessor has it. The compiler finds every call site.

| 6.0 | 6.1 |
|---|---|
| `declaration.IsPublic()`, `IsInternal()`, `IsPrivate()` | `declaration.IsPublic`, `IsInternal`, `IsPrivate` |
| `declaration.IsStatic()`, `IsAbstract()`, `IsVirtual()`, `IsOverride()`, `IsSealed()`, `IsPartial()` | the same without parentheses |
| `field.IsStatic`, `constructor.IsStatic` | unchanged, now inherited |

`HasAttribute(name)`, `Attribute(name)`, `InheritsFrom(name)` and `Implements(name)` take an argument
and stay methods. Each also has a generic sibling, `HasAttribute<ObsoleteAttribute>()`,
`Implements<IDisposable>()` and so on, and `TypeReference` has `Is<T>()` and `Mentions<T>()`, so a
rule no longer needs `nameof(...)` for a type it can reference.

The accessibility checks read the effective accessibility, the language default included: a class member
without a modifier is `IsPrivate`, an interface member `IsPublic`. The modifier checks read what is
written: a body-less interface member is abstract to the compiler but not `IsAbstract` here.

New, so a rule no longer reads `Modifiers.Contains(...)` or `Accessibility == ...` itself:

| Where | New |
|---|---|
| every declaration | `IsProtected` (exactly `protected`), `IsProtectedInternal`, `IsPrivateProtected`, `IsNew`, `IsExtern`, `IsUnsafe` |
| `TypeDeclaration` | `IsReadOnly` (`readonly struct`), `IsFile` (file-local type) |
| `Struct` | `IsRefStruct` |
| `Method` | `IsReadOnly` (`readonly` struct member), `ReturnsVoid`, `ReturnsTask` |
| `LocalFunction`, `Delegate` | `ReturnsVoid`, `ReturnsTask`; `LocalFunction.IsGeneric` |
| `Field` | `IsVolatile`, `IsFixed` |
| `Parameter` | `IsRef`, `IsRefReadOnly`, `IsOut`, `IsIn`, `IsScoped` |
| `WholeType` | `IsPublic`, `IsStatic`, `IsAbstract`, `IsSealed`, true when any part writes it |

`ReturnsTask` is `ReturnType.IsTask` and answers whether the result is awaitable; `IsAsync` answers
whether the `async` modifier is written. A `Task<int> Load() => ...` is the first, not the second.

`Property.IsReadOnly` and `Indexer.IsReadOnly` keep their meaning, no `set` accessor; `Field.IsReadOnly`,
`TypeDeclaration.IsReadOnly` and `Method.IsReadOnly` read the `readonly` modifier.

---

## 6.1.6 Fields and local variables point at their declaration

`Location` and `SourceCode` of a `Field` or a `LocalVariable` used to describe different text: `SourceCode`
was the whole declaration (`private static int _count = 0;`), `Location` only the declarator (`_count = 0`)
or the name. Every other element points at the text it quotes, so a rule that showed `SourceCode` at
`Location`, or a fix that replaced that span, quoted or replaced the wrong code.

Now `Location` is always the place of `SourceCode`:

| Kind | `SourceCode` (unchanged) | `Location` before | `Location` now |
|---|---|---|---|
| field | `private int _count = 0;` | `_count = 0` | the declaration, attributes included |
| local declaration | `var x = Load();` | `x = Load()` | the statement |
| `using (...)`, `for`, `fixed` | `var x = Open()` | `x = Open()` | the declaration part |
| foreach, catch | `var item`, `Exception ex` | `item`, `ex` | `var item`, `Exception ex` |
| `out var`, pattern, deconstruction | `var x`, `Foo x`, `var (a, b)` | `x` | the whole expression |

The variables of one declaration share its location: `_a` and `_b` of `private int _a, _b;` both point at
the declaration, `left` and `right` of `var (left, right) = ...` both at `var (left, right)`. `Name` tells
them apart. The start line stays the same for a declaration on one line; only the column and the end move.

# Migrating to Solution.Parser 6.0

6.0 makes the API shorter: fewer wrapper types, fewer `.Value` hops, names that read the way .NET
names read. Nothing here changes what a rule reports. Every change is a rename or a removed
indirection, so **the compiler finds all of them**; work through the build errors with the tables
below. Coming from 4.x or older, do the 5.0 migration further down first.

## For the AI assistant doing this migration

- Apply the tables mechanically until the build is green. No rule should report a different number of
  findings afterwards; if one does, stop and say which.
- Prefer the new shortcuts where the old chain is spelled out by hand (`SolutionFile.Find`,
  `solution.Project(name)`, `call.Passes`, `ShouldBeEmpty`), but do not restructure rules beyond that.

## 6.0.1 Renames

| 5.x | 6.0 |
|---|---|
| `FullQualifiedName` (C# and XAML) | `FullyQualifiedName` |
| `NameSpace` (type), `tree.NameSpace`, `tree.NameSpaces` | `Namespace`, `tree.Namespace`, `tree.Namespaces` |
| `declaration.SyntaxTree`, `tree.SyntaxTree`, `statement.SyntaxTree` (the source as `string`) | `SourceCode` |
| `FileNameWithoutExtenion` | `FileNameWithoutExtension` |
| `solution.ProductiveProjects` | `solution.ProductionProjects` |
| `solution.ProductiveTrees` | `solution.ProductionTrees` |
| `call.Argument("name")` | `call.ArgumentFor("name")` |
| `using.Value` | `using.Name` |

`SyntaxTree` became `SourceCode` because the string was easily mistaken for Roslyn's `SyntaxTree`,
which `call.Roslyn` hands out for real. `Method.MethodValue` and `Method.MethodBody` keep working.

## 6.0.2 No more `.Value`

The `ImmutableSemanticType` wrappers are gone. A file is a plain `System.IO.FileInfo` (see 6.0.6), and
the package types are plain strings.

| 5.x | 6.0 |
|---|---|
| `fileInfo.Value.FullName` | `fileInfo.FullName` |
| `fileInfo.Value.Name` | `fileInfo.Name` |
| `fileInfo.Value.Directory` | `fileInfo.Directory` |
| `fileInfo.Value` (the `FileInfo`) | `fileInfo`, it is the `FileInfo` now |
| `project.ProjectFileInfo.Value.FullName` | `project.Path` |
| `project.ProjectFileInfo.FileNameWithoutExtenion` | `project.Name` |
| `package.PackageId.Value` | `package.Id` |
| `package.PackageVersion.Value` | `package.Version` |
| `package.PackageTargetFrameworkVersion.Value` | `package.TargetFramework` |
| `packageReference.PackageVersion.Value` | `packageReference.Version` |
| `field.Initializer?.Value` (also on properties and event fields) | `field.Initializer`, a `string?` |
| `IXamlFileInfo`, `ISpecificFileInfo` | `FileInfo` |

## 6.0.3 Finding a solution: `SolutionFile.Find`

`SolutionFileName` and `FindSolutionFileReverseFrom` are internal now; `SolutionFile.Find` does both
steps and parses the result.

| 5.x | 6.0 |
|---|---|
| `new SolutionFileName("X.sln").FindSolutionFileReverseFrom(dir).Parse()` | `SolutionFile.Find("X.sln", dir)` |
| `SolutionFileName.WithAnySolutionFormat("X").FindSolutionFileReverseFrom(dir).Parse()` | `SolutionFile.Find("X", dir)` |
| `...FindSolutionFileReverseFrom(dir).Parse(ParseMode.WithSymbols)` | `SolutionFile.Find("X.sln", ParseMode.WithSymbols, dir)` |
| `new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory)` as start | leave `dir` out, that is the default |

For a solution whose path is already known, `SolutionFile.Parse(path)`, see 6.0.6.

## 6.0.4 `Named` returns a list everywhere

`attributes.Named("Obsolete")` returned the first match; it now returns every match, like `Named` on
any other list. For a single attribute use `declaration.Attribute("Obsolete")`. `Named` works on every
declaration list now, `tree.AllMethods().Named("Dispose")` included.

## 6.0.5 New shortcuts

```csharp
var solution = SolutionFile.Find("MySolution.sln");                          // was: new SolutionFileName(..).FindSolutionFileReverseFrom(new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory)).Parse()
var solution = SolutionFile.Find("MySolution.sln", ParseMode.WithSymbols);
var project  = solution.Project("My.Sample");                                // was: solution.Projects.Single(p => p.ProjectFileInfo.FileNameWithoutExtenion == "My.Sample")
where call.Passes("writeResponse", true)                                     // was: call.Argument("writeResponse")?.Is(true) == true
var code     = CodeBase.FromSource(code).WithSymbols();                      // one file in memory
findings.ShouldBeEmpty("Properties must be immutable");                      // using Solution.Parser.Core
```

## 6.0.6 Plain `FileInfo`, parsed by the type you get

The typed file infos are gone: `CSharpFileInfo`, `XamlFileInfo`, `ProjectFileInfo`, `SolutionFileInfo`,
`NuspecFileInfo`, their base `SpecificFileInfo`, as well as `AssemblyFileInfo`, `StyleCopSettingsFileInfo`
and `ClassCreator`. A file is a `System.IO.FileInfo`; what kind of file it is shows in the type parsing
it returns, so `Parse` is a static method of that type and takes a path or a `FileInfo`. This also
applies when you already moved to 6.0.0.

| Before | Now |
|---|---|
| `new SolutionFileInfo(path).Parse()` | `SolutionFile.Parse(path)` |
| `new SolutionFileInfo(path).Parse(ParseMode.WithSymbols)` | `SolutionFile.Parse(path, ParseMode.WithSymbols)` |
| `ProjectFileParser.Parse(new ProjectFileInfo(path))` | `ProjectFile.Parse(path)` |
| `new CSharpFileInfo(path).Parse()` | `CSharpSyntaxTree.Parse(path)` |
| `files.GetCSharpFiles().Select(c => c.Parse())` | `files.GetCSharpFiles().Select(CSharpSyntaxTree.Parse)` |
| `new XamlFileInfo(path).Parse()`, `.Parse(content)` | `XamlSyntaxTree.Parse(path)`, `XamlSyntaxTree.Parse(fileInfo, content)` |
| `NuSpecParser.Parse(new NuspecFileInfo(path))` | `NuspecFile.Parse(path)` |
| `solution.SolutionFileInfo` | `solution.FileInfo`, or `solution.Name` and `solution.Path` |
| `project.ProjectFileInfo` | `project.FileInfo`, or `project.Name` and `project.Path` |
| `nuspec.NuspecFileInfo` | `nuspec.FileInfo` |
| `solution.SolutionFileInfo.IsSlnx` | `solution.FileInfo.Extension == ".slnx"` |
| `fileInfo.FileNameWithoutExtension` | `Path.GetFileNameWithoutExtension(fileInfo.Name)` |
| `fileInfo.File` | `fileInfo` |

`GetCSharpFiles()` and `GetXamlFiles()` return `ImmutableList<FileInfo>`. `XamlSyntaxTree.FileInfo` is a
`FileInfo?`. A `FileInfo` compares by instance, not by path: compare `FullName` where two infos of the
same file used to be equal.

---

# Migrating to Solution.Parser 5.0

This release changes behaviour that older versions got wrong. Some of it the compiler catches. Some
of it does not, and that part silently changes what your code rules report.

## For the AI assistant doing this migration

Work through the phases in order. Do not skip phase 3 — it is the only one the compiler cannot help
with, and it is the one that changes results.

1. **Phase 1** — update the package reference.
2. **Phase 2** — mechanical renames. Apply all of them; the build tells you when you are done.
3. **Phase 3** — silent behaviour changes. **Read every rule that touches the listed members and
   decide per rule.** Code that still compiles here may now report a different number of findings.
4. **Phase 4** — construction changed, only relevant if you build the models yourself.
5. **Phase 5** — verify.

Rules about how to report back:
- When a rule's finding count changes, do not "fix" it by loosening the rule. In almost every case
  the old count was wrong. Say which rule changed, from what to what, and why.
- Do not introduce `AllMethods()` / `AllTypes()` everywhere just to keep old numbers. Pick the one
  that matches what the rule means. Phase 3.1 explains the choice.
- If a rule becomes trivially true or trivially false after the change, it was probably broken
  before. Flag it rather than deleting it.

---

## Phase 1 — Package

One package, as before:

```xml
<PackageReference Include="Solution.Parser" Version="5.0.0" />
```

It now contains several assemblies (`Solution.Parser.CSharp`, `.Xaml`, `.Project`, `.Sln`,
`.Nuspec`, `.AspNet`, `.Core`). Nothing to change in the project file — but the namespaces moved, see
phase 2.

---

## Phase 2 — Mechanical renames

The compiler catches all of these.

### 2.1 Namespaces

| Before | Now |
|---|---|
| `Solution.Parser.Common` | `Solution.Parser.Core` |
| `Solution.Parser.Solution` | `Solution.Parser.Sln` |
| `Solution.Parser.XAML` | `Solution.Parser.Xaml` |
| `Solution.Parser.CSharp` | unchanged |

### 2.2 Types and members

| Before | Now |
|---|---|
| `XAMLFileInfo` | `XamlFileInfo` |
| `project.CSharpFileInfos` | `project.SourceFiles.GetCSharpFiles()` |
| `project.XAMLFileInfos` | `project.SourceFiles.GetXamlFiles()` |
| `class.Interfaces` | `class.BaseTypes`, or `class.Implements("IFoo")` |
| `element.Controls` (XAML) | `element.Children` |
| `element.LineNumber` (XAML) | `element.Location` |
| `element.DataTemplates` (XAML) | `tree.AllTemplates()` / `tree.AllDataTemplates()` |

`SourceFiles` is a plain `ImmutableList<FileInfo>`; `GetCSharpFiles()` and `GetXamlFiles()` are extension
methods on `IEnumerable<FileInfo>`, so they need the matching `using`:

```csharp
using Solution.Parser.CSharp;   // for GetCSharpFiles()
using Solution.Parser.Xaml;     // for GetXamlFiles()

var csharp = project.SourceFiles.GetCSharpFiles();
```

### 2.3 Type hierarchy

`Record` no longer derives from `Class`, `Class` no longer derives from `Interface`, `Struct` no
longer derives from `Class`. They are now siblings below `TypeDeclaration`.

| Before | Now |
|---|---|
| `if (x is Interface)` matched classes too | it matches interfaces only |
| `if (x is Class)` matched records and structs too | it matches classes only |
| no common base | `TypeDeclaration`, with `Kind` of `TypeKind` |

```csharp
// any declared type, regardless of kind
foreach (TypeDeclaration type in tree.AllTypes())
{
    if (type.Kind == TypeKind.RecordStruct) { }
}
```

`tree.Classes`, `.Records`, `.Interfaces`, `.Structs`, `.Enums` still exist as filtered views over
`tree.Types`. Same for `NestedClasses`, `NestedStructs`, `NestedInterfaces`, `NestedEnums` over
`NestedTypes`.

### 2.4 XAML types

| Before | Now |
|---|---|
| `Window : UserControl` | siblings below `Root`, told apart by `RootKind` |
| `DynamicResource : StaticResource` | siblings, with a shared `ResourceReference` |
| `DataTemplate` | `Template`, with `Kind` |
| `ResourceDictionary` | `ResourceDictionaryRoot` |
| `ResourceDictionaryControl` | `ResourceDictionaryElement` |

---

## Phase 3 — Silent behaviour changes

**This is the part that matters.** Everything here still compiles. It just means something else now.

### 3.1 Member lists hold only what a type declares itself

Before, every member list was built from a recursive walk that crossed type boundaries. A type
reported the members of its nested types as its own, and a nested type appeared again at file level.

```csharp
class Outer { void A(); class Inner { void B(); } }
```

| Expression | Before | Now |
|---|---|---|
| `tree.Classes` | `Outer`, `Inner` | `Outer` |
| `outer.Methods` | `A`, `B` | `A` |
| `outer.NestedClasses` | every nested type at any depth | direct children only |

**Decide per rule which one it means:**

```csharp
type.Methods         // the methods this type declares          <- usually what a rule means
type.AllMethods()    // this type and every type nested in it   <- the old behaviour
tree.AllTypes()      // every type of the file, nested included
tree.AllMethods()    // every method of the file
type.DescendantTypes()        // nested types at any depth, excluding the type itself
type.SelfAndDescendantTypes() // the type and all of them
```

A rule like "a type must not have more than 20 methods" wants `type.Methods` — with the old
behaviour a class with several small nested types could fail for no reason. A rule like "no method
may be named `Foo`" wants `tree.AllMethods()`, which is what it effectively got before.

There are equivalents across a whole solution:

```csharp
ProductiveCode.AllTypes()   // IEnumerable<CSharpSyntaxTree>
```

### 3.2 `SyntaxTree` on a member is the member, not the file

`Method`, `Field`, `Event`, `EventField` and `EnumField` returned **the source of the whole file**
from `SyntaxTree`. They now return their own source.

```csharp
method.SyntaxTree   // before: the whole file.  now: "public void Go() { }"
tree.SyntaxTree     // the whole file, if that is what you want
```

Any rule doing `method.SyntaxTree.Split(...)`, `.Contains(...)` or a regex over it was scanning the
entire file per member. Those rules changed both in speed and in result. A line-counting rule in
particular was measuring the file, not the member — use `method.LineCount` now.

`Class`, `Record`, `Struct`, `Interface`, `Enum` and `Property` were already correct and did not
change. `Method.MethodValue` and `Method.MethodBody` keep their old meaning.

### 3.3 A shared field declaration reports every variable

```csharp
private int _a, _b, _c;
```

Before: one `Field`, named `_a`. Now: three. A rule over field naming now sees `_b` and `_c` for the
first time and may report new findings. `field.IsPartOfMultiVariableDeclaration` tells you they
share a declaration.

### 3.4 Modifiers that used to go missing

`sealed`, `virtual`, `override`, `new`, `async`, `extern`, `unsafe`, `volatile`, `file`, `fixed`,
`ref`, `in`, `out`, `scoped` were dropped. `readonly` was recognised on fields only, so a
`readonly struct` looked mutable.

Any rule filtering on those now sees declarations it never saw before. Predicates:

```csharp
declaration.IsSealed() / IsVirtual() / IsOverride() / IsAbstract() / IsStatic() / IsPartial()
```

Since 6.1 they are properties, written without parentheses; see 6.1.5.

### 3.5 `IsNullable` reads the type, not the text

`Property.IsNullable` was `Type.Contains('?')`. `List<int?>` therefore counted as nullable. It now
reflects the annotation on the property type itself.

### 3.6 `IsReadOnly` reads the accessors, not the text

`Property.IsReadOnly` was `!source.Contains("set;")`. A setter with a block (`set { }`) was missed
entirely; so was an expression-bodied one.

The meaning is unchanged on purpose: **read only means there is no `set` accessor, and `init` still
counts as read only** — that is what an immutability rule asks about. New, if you need the
distinction: `IsInitOnly`, `HasGetter`, `HasSetter`, `Accessors.Get/Set/Init`.

### 3.7 `IsAsync`

`Method.IsAsync` now reports the `async` **modifier**. The old extension method, which guessed from
`ReturnParameter.Contains("Task")`, still exists and still behaves as before. A method returning
`Task` without `async` is no longer reported as async by the property.

### 3.8 `Statements` means top-level statements

`tree.Statements` returned every statement found anywhere in the file. It now holds the top-level
statements of the file, which is empty unless it is the entry-point file.

### 3.9 Accessibility has a default

`declaration.Accessibility` resolves the language default when no modifier is written: a class
member is `Private`, an interface member is `Public`, a type in a namespace is `Internal`. Before,
an absent modifier was indistinguishable from an explicit `private`. A rule such as "no public
fields" is only writable now — and will find things.

### 3.10 XAML: the element tree

| Expression | Before | Now |
|---|---|---|
| `element.Controls` | every descendant, each duplicated | `element.Children`, direct children only |
| `element.Parent` | always `null` | the element this one is written in |
| `element.Styles` | always empty | `tree.AllStyles()` |
| `element.DataContext` | set on every element | `null` unless the element sets one |
| `<Grid.RowDefinitions>` | a child element named `Grid.RowDefinitions` | a `PropertyElement` in `element.PropertyElements` |
| attached property `Grid.Row` | named `RowProperty` | `Name` is `Row`, `FullQualifiedName` is `Grid.Row`, `DependencyPropertyName` is `RowProperty` |
| `x:Name` vs `Name` | both called `Name` | `Property.Prefix` and `Property.IsXamlDirective` tell them apart |

Any rule that walked `Controls` was seeing duplicates and will now report fewer findings. The
recursive walk is available explicitly:

```csharp
tree.AllElements() / DescendantElements() / SelfAndDescendantElements()
tree.AllStyles() / AllSetters() / AllTriggers() / AllBindings() / AllResources()
tree.AllTemplates() / AllDataTemplates() / AllMarkupExtensions()
element.Ancestors() / AncestorsAndSelf()
tree.FindByName("x") / FindByKey("x") / OfTypeName("Button")
```

A XAML file that could not be fully read used to throw and lose the whole file. It now parses as far
as it can and reports the rest on `tree.Diagnostics` / `tree.HasDiagnostics`.

---

## Phase 4 — Construction

Only relevant if you build model instances yourself, for example in tests. The models are records
with init properties instead of positional parameters:

```csharp
// before
new Class(nameSpace, name, modifiers, /* ... 17 more ... */);

// now
new Class { Name = name, FullQualifiedName = fqn, NameSpace = ns, SyntaxTree = src, FilePath = path };
```

`Name`, `FullQualifiedName`, `SyntaxTree`, `FilePath` and (on a type) `NameSpace` are `required`;
everything else defaults to empty. Same change on the XAML side (`new Control { TypeName = ... }`).

---

## Phase 5 — Verify

1. Build. Phase 2 is done when it compiles.
2. Run the rule suite and **compare the finding count of every rule against the previous run.**
   Changes are expected — sections 3.1 through 3.9 each cause some. What you want is to be able to
   name the reason for each one.
3. Look for rules that now report *zero* findings. A rule that never fails proves nothing, and a
   rule that was passing only because of a bug is worth knowing about.
4. `tree.HasParseErrors` is new. Worth one rule of its own:

```csharp
[TestMethod]
public void No_File_Has_Syntax_Errors()
{
    var broken = ProductiveCode.Where(t => t.HasParseErrors)
                               .Select(t => $"{t.FileName}: {t.Diagnostics.First(d => d.IsError).Message}");

    Assert.IsFalse(broken.Any(), string.Join(Environment.NewLine, broken));
}
```

---

## What you can use now that you could not before

Every declaration carries a `Location` that renders as `path(line,column)`, which test runners and
IDEs turn into a clickable link:

```csharp
var findings = from tree in ProductiveCode
               from type in tree.AllTypes()
               from property in type.Properties
               where !property.IsReadOnly
               select $"{property.Location}: {type.FullQualifiedName}.{property.Name} is mutable";

// D:\repo\src\Person.cs(12,5): My.Sample.Person.Name is mutable
```

Also new on declarations: `Accessibility`, `Documentation` (the XML comment, with `Summary`,
`Returns`, `Parameters`, `IsDocumented`), `TypeParameters` with their constraints, `LineCount`, and
attributes split into `PositionalArguments` and `NamedArguments`. `HasAttribute("Obsolete")` matches
`[Obsolete]`, `[ObsoleteAttribute]` and `[System.ObsoleteAttribute]` alike, and
`HasAttribute<ObsoleteAttribute>()` / `Attribute<ObsoleteAttribute>()` (constrained to `Attribute`)
replace `HasAttribute(nameof(ObsoleteAttribute))`.

Types report `Indexers`, `Operators`, `Delegates` and `Finalizers`, which were dropped entirely
before. Methods report `IsExpressionBodied`, `IsIterator`, `IsPartialDefinition` and
`ExplicitInterfaceSpecifier`. Usings report `IsGlobal`, `IsStatic` and `Alias`. Files report
`AssemblyAttributes` and `NameSpaces`.
