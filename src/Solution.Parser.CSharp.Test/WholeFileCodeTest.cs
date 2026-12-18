using System.Collections.Immutable;
using System.Linq;
using AspNetCore.Simple.MsTest.Sdk;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using static Solution.Parser.CSharp.Test.ParseHelper;

namespace Solution.Parser.CSharp.Test
{
    /// <summary>
    /// The file wide lists hold all code of the file: the top level statements and what sits outside any
    /// body, initializers, parameter defaults and attribute arguments. A rule that walks
    /// <c>tree.StringLiterals</c> must not miss a secret written into a field initializer.
    /// </summary>
    [TestClass]
    public class WholeFileCodeTest
    {
        private static readonly CSharpSyntaxTree Program = ParseCode("""
                                                                     var builder = WebApplication.CreateBuilder(args);
                                                                     await builder.Build().RunAsync();

                                                                     static void Helper() => Console.WriteLine("helper");
                                                                     """);

        private static readonly CSharpSyntaxTree Service = ParseCode("""
                                                                     namespace Shop;

                                                                     [Route("api/users")]
                                                                     public class UserService(IClock clock) : Base(clock.Now())
                                                                     {
                                                                         private readonly HttpClient _client = new HttpClient { BaseAddress = new Uri("https://x") };

                                                                         public string Secret { get; } = "p@ss";

                                                                         public void Save(string mode = "fast")
                                                                         {
                                                                             var now = DateTime.Now;
                                                                             Log("saved");
                                                                         }

                                                                         public class Inner
                                                                         {
                                                                             public int Value => Compute();
                                                                         }
                                                                     }
                                                                     """);

        [TestMethod]
        public void Top_Level_Statements_Are_A_Member_With_A_Body()
        {
            var program = Program.TopLevelStatements;

            Assert.That.IsTrue(Program.HasTopLevelStatements,
                               because: "a rule asks for the entry file by its statements, not by its file name",
                               fix: "Build TopLevelStatements from the global statements");

            Assert.That.IsTrue(program!.IsAsync,
                               because: "top level statements with await make an async Main",
                               fix: "Add the async modifier when the body awaits");

            Assert.That.Contains(Program.MembersWithBody, program,
                                 because: "a rule about bodies covers Program.cs without a case of its own",
                                 fix: "Put the top level statements first in MembersWithBody");

            Assert.That.AreEqual(["CreateBuilder", "RunAsync", "Build", "WriteLine"],
                                         Program.Invocations.Select(c => c.Name),
                                         because: "every call of the file, those of a top level local function included, an outer call before the call it is made on",
                                         fix: "Take the calls of the top level statements into tree.Invocations");

            Assert.That.IsFalse(Service.HasTopLevelStatements,
                                because: "a file of types only has no top level statements",
                                fix: "Leave TopLevelStatements null without global statements");
        }

        [TestMethod]
        public void Code_Outside_Bodies_Is_Part_Of_The_File_Wide_Lists()
        {
            Assert.That.AreEqual(["api/users", "https://x", "p@ss", "fast", "saved"],
                                         Service.StringLiterals.Select(s => s.Value),
                                         because: "attribute arguments, initializers and parameter defaults hold strings too, in source order",
                                         fix: "Scan the expressions outside bodies and merge them by position");

            Assert.That.AreEqual(["HttpClient", "Uri"],
                                         Service.ObjectCreations.Select(c => c.TypeName),
                                         because: "an object created in a field initializer is created all the same",
                                         fix: "Scan field initializers for object creations");

            Assert.That.AreEqual(["Now", "Log", "Compute"],
                                         Service.Invocations.Select(c => c.Name),
                                         because: "the argument to a primary constructor base call is a call of the file",
                                         fix: "Scan the arguments of base(...) and of primary constructor base types");

            Assert.That.IsTrue(Service.MemberAccesses.Any(a => a.SourceCode == "DateTime.Now"),
                               because: "member accesses of bodies stay in the list",
                               fix: "Keep the members' accesses in the file wide list");

            Assert.That.IsTrue(Service.AllExpressions.Any(e => e.SourceCode == "\"fast\""),
                               because: "a parameter default is an expression of the file",
                               fix: "Add the expressions outside bodies to AllExpressions");
        }

        [TestMethod]
        public void Every_Declaration_Of_The_File_Carries_Its_Attributes()
        {
            Assert.That.AreEqual(["UserService", "_client", "Secret", "Save", "Inner", "Value"],
                                         Service.Declarations.Select(d => d.Name),
                                         because: "types and members of every depth, in source order",
                                         fix: "Join the types with their members and order them by position");

            Assert.That.AreEqual(["Route"],
                                         Service.Declarations.SelectMany(d => d.Attributes).Select(a => a.Name),
                                         because: "the attributes of every declaration are reached through it",
                                         fix: "Keep Attributes on each declaration");
        }

        [TestMethod]
        public void An_Element_Knows_The_Member_And_The_Type_Around_It()
        {
            var log = Service.Invocations.Single(c => c.Name == "Log");
            var compute = Service.Invocations.Single(c => c.Name == "Compute");
            var secret = Service.StringLiterals.Single(s => s.Value == "p@ss");

            Assert.That.AreEqual("Save", Service.MemberContaining(log)?.Name,
                                 because: "the call sits in the body of Save",
                                 fix: "Find the innermost member whose span holds the element");

            Assert.That.AreEqual("Inner", Service.TypeContaining(compute)?.Name,
                                 because: "the innermost type around the call is the nested one",
                                 fix: "Take the smallest type span around the element");

            Assert.That.IsNull(Service.MemberContaining(secret),
                               because: "a property initializer sits in no body",
                               fix: "Return null when no member holds the element");

            Assert.That.AreEqual("UserService", new[] { Service, Program }.ToImmutableList().TypeContaining(secret)?.Name,
                                 because: "many files find the element in its own file",
                                 fix: "Look the tree up by the file path of the element");
        }
    }
}
