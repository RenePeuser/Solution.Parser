---
name: solution-parser
description: How to write architecture and code rules as plain unit tests with the NuGet package Solution.Parser. Use when a project references Solution.Parser, or when writing or fixing a code rule that queries a solution, its projects, C# code (classes, methods, statements, expressions, patterns, invocations, types) or XAML with LINQ, reporting findings as path(line,column) with ShouldBeEmpty, resolving calls with ParseMode.WithSymbols, reading csproj, Directory.Build.props or Directory.Packages.props, or migrating rules from an older Solution.Parser major.
---

# Solution.Parser

Reads a whole solution (sln and slnx), its projects, C# code and XAML into a typed model made for LINQ.
A code rule is a query that finds violations plus an assertion that it finds nothing. It runs as an ordinary
unit test (MSTest, xUnit, NUnit). No Roslyn visitors, no `SyntaxKind`.

This skill is shipped inside the NuGet package and always matches the package version you reference.
Full API cheat sheet and a cookbook of ready rules: [REFERENCE.md](REFERENCE.md).

## Rules that prevent most mistakes

1. **A rule is `findings.ShouldBeEmpty("why")`.** Build a query that selects one message string per violation and
   assert it is empty. Never `Assert.AreEqual(0, ...)` on a count: the finding list in the failure message is the point.
2. **Every finding starts with a location.** `$"{x.Location}: ..."`. `Location.ToString()` renders
   `path(line,column)`, which test runners and IDEs turn into a link. A finding without it is hard to act on.
   To point at a part of a declaration use `method.Header`, `method.Identifier`, `call.Segment`: each has its own `Location`.
3. **Walk the code the way you read it:** file, type, member, statement, its parts. Parts hang only on their parent:
   `method.TryStatements` then `tryStatement.Catches`, `method.Loops` then `loop.Loops`. There is no
   `method.Catches` shortcut, and a catch is not a statement of the method.
4. **Use the file wide lists instead of recursion.** `trees.Methods`, `trees.MembersWithBody`, `trees.Invocations`,
   `trees.Properties` ... exist on one tree (`CSharpSyntaxTree`) and on a list of trees (`solution.ProductionTrees`).
   Lists are built once and cached; asking twice is free.
5. **`type.Methods` is non-recursive.** It holds what the type declares itself. Use `type.AllMethods()`,
   `type.DescendantTypes()` or `tree.AllTypes()` to reach nested types. `tree.Classes` etc. include nested types.
6. **States are properties, questions with an argument are methods.** `method.IsAsync`, `field.IsReadOnly`,
   `type.IsSealed` against `HasAttribute("Obsolete")`, `Implements("IDisposable")`, `InheritsFrom("ControllerBase")`.
   Prefer the generic sibling when the rule project can reference the type: `HasAttribute<ObsoleteAttribute>()`.
7. **Syntax cannot tell whose method a call is.** `Sleep(100)` could be anything. When a rule needs the bound method,
   the parameter an argument fills or the package a method comes from, parse with `ParseMode.WithSymbols` and use
   `call.Method`, `call.ArgumentFor(...)`, `call.Passes(...)`. With `SyntaxOnly` a symbol access throws on purpose.
8. **Types are structures, not strings.** Use `TypeReference` / `ReturnType` (`.Is("ILogger")`, `.UnwrapTask()`,
   `.IsMutableCollection`, `.Mentions("DateTime")`), not `Type.Contains("<")` or string cutting.
9. **Test the rule against broken code too.** A rule that never fails proves nothing. Parse a bad snippet from memory
   with `CodeBase.FromSource(code)` (add `.WithSymbols()` for symbols) and assert the rule reports it.
10. **Nothing is evaluated in MSBuild files.** `$(...)` stays as written and conditional declarations are reported
    (`IsConditional`), not decided. Do not expect resolved property values from an unconditional-looking chain.

## Setup

```sh
dotnet add package Solution.Parser
```

One package, all assemblies inside. Namespaces: `Solution.Parser.Core` (`ShouldBeEmpty`), `.CSharp` (model and queries),
`.Sln` (`SolutionFile`), `.Xaml`, `.Project`, `.Nuspec`, `.AspNet`.

```csharp
using Solution.Parser.Core;
using Solution.Parser.CSharp;
using Solution.Parser.Sln;

var solution = SolutionFile.Find("MySolution.sln");   // searched upwards from the running test; ".slnx" or no extension also work

var findings = from property in solution.ProductionTrees.Properties
               where !property.IsReadOnly
               select $"{property.Location}: {property.FullyQualifiedName} is mutable";

findings.ShouldBeEmpty("Properties must be immutable");
```

A failing rule prints every finding on its own line:

```
Properties must be immutable. 2 findings:
  D:\repo\src\Person.cs(12,5): My.Sample.Person.Name is mutable
```

Parse the solution **once per test run** (e.g. `[AssemblyInitialize]` or a static field in a base class), not per test.
The solution has to be restored, which it is whenever its tests run; symbols are built from `obj/project.assets.json`.

## Where to start

| You want | Start at |
|---|---|
| Projects, test vs production, packages | `solution.Projects`, `ProductionProjects`, `UnitTestProjects`, `project.PackageReferences` |
| All C# code | `solution.ProductionTrees`, `solution.UnitTestTrees`, `project.Trees` |
| One file | `CSharpSyntaxTree.Parse(path)` |
| Code in memory (rule tests) | `CodeBase.FromSource(code)`, `CodeBase.FromSources(("A.cs", a), ("B.cs", b))` |
| Types and members | `trees.Classes / Records / Structs / Interfaces / Enums`, `trees.Methods / Properties / Fields / Constructors` |
| Everything with a body | `trees.MembersWithBody`, then `.Invocations`, `.LocalVariables`, `.AllExpressions` |
| Statements | `method.TryStatements / IfStatements / Loops / SwitchStatements / Returns / Throws` |
| Calls | `trees.Invocations`, `.Named("X")`, `call.Target`, `call.Arguments`, `call.NamedArgument("x")` |
| csproj, props, targets | `project.Property(MsBuildNames.Property.TargetFramework)`, names as constants in `MsBuildNames` (never strings), `project.MsBuildFile`, `solution.DirectoryBuildProps`, `solution.DirectoryPackagesProps` |
| XAML | `XamlSyntaxTree.Parse(path)`, `tree.AllBindings()`, `tree.AllStyles()`, `tree.FindByName("X")` |
| Bound methods, parameters, packages | `SolutionFile.Find(name, ParseMode.WithSymbols)` |

Details, naming of every list and a cookbook of ready rules: [REFERENCE.md](REFERENCE.md).

## Migrating from an older major

The renames are mostly caught by the compiler. What still compiles but reports something different is listed in the
package's migration guide; the common ones: `type.Methods` no longer holds nested types' methods (`AllMethods()`),
`tree.Classes` includes nested classes again since 6.1, `trees.AllMethods()` became the property `trees.Methods`,
`call.Argument("x")` became `call.ArgumentFor("x")` or `call.Passes("x", value)`, and namespaces `Common`, `Solution`,
`XAML` are now `Core`, `Sln`, `Xaml`.
