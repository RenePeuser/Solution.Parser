using System;
using System.Linq;
using System.Threading;
using AspNetCore.Simple.MsTest.Sdk;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using static Solution.Parser.CSharp.Test.ParseHelper;

namespace Solution.Parser.CSharp.Test
{
    /// <summary>
    /// A rule asks "is this Thread.Sleep?" and "is this DateTime.Now?" without listing every way the type
    /// can be written, and asks any member with a body whether it is async or returns a task.
    /// </summary>
    [TestClass]
    public class CallMatchingTest
    {
        private static readonly CSharpSyntaxTree Tree = ParseCode("""
                                                                  using System;
                                                                  using System.Threading;
                                                                  using System.Threading.Tasks;

                                                                  public class Worker
                                                                  {
                                                                      private readonly Thread thread = new(() => { });

                                                                      public Worker() => Thread.Sleep(1);

                                                                      public void Short() => System.Threading.Thread.Sleep(2);

                                                                      public void Global() => global::System.Threading.Thread.Sleep(3);

                                                                      public void Foreign() => Other.Thread.Sleep(4);

                                                                      public void OnVariable() => thread.Join();

                                                                      public Task Later(CancellationToken token) => Task.Delay(5, cancellationToken: token);

                                                                      public async Task Run() => await Task.Yield();

                                                                      public DateTime Clock() => DateTime.Now > DateTime.UtcNow ? this.Now : System.DateTime.Today;

                                                                      public DateTime Now => default;
                                                                  }
                                                                  """);

        [TestMethod]
        public void Calls_Matches_The_Type_However_It_Is_Written()
        {
            Assert.That.AreEqual(["System.Threading.Thread.Sleep(2)", "global::System.Threading.Thread.Sleep(3)", "Thread.Sleep(1)"],
                                 Tree.Invocations.Where(call => call.Calls<Thread>(nameof(Thread.Sleep))).Select(call => call.SourceCode),
                                 because: "the short, the qualified and the global name all call Thread.Sleep, another namespace's Thread does not",
                                 fix: "Check Invocation.Calls and TypeNames.Name");

            Assert.That.IsFalse(Tree.Invocations.Single(call => call.Name == "Join").Calls<Thread>(),
                                because: "a call on a variable of the type needs symbols, the syntax only knows the type by its name",
                                fix: "Only match a target that is written as a type name");

            Assert.That.IsTrue(Tree.Invocations.First(call => call.Name == "Sleep").Calls(typeof(Thread), nameof(Thread.Sleep)),
                               because: "a static class cannot be a type argument, so it is given as a Type",
                               fix: "Check Invocation.Calls(Type, params string[])");

            Assert.That.IsTrue(Tree.Invocations.Single(call => call.Name == "Delay").Calls("Task", "Yield", "Delay"),
                               because: "any of the given names counts, and the type can be named by text",
                               fix: "Check Invocation.Calls(string, params string[])");
        }

        [TestMethod]
        public void Is_Matches_A_Member_Read_On_The_Type()
        {
            Assert.That.AreEqual(["DateTime.Now", "DateTime.UtcNow"],
                                 Tree.MemberAccesses.Where(access => access.Is<DateTime>(nameof(DateTime.Now), nameof(DateTime.UtcNow))).Select(access => access.SourceCode),
                                 because: "this.Now is a member of the class, not of DateTime, and Today was not asked for",
                                 fix: "Check MemberAccess.Is");

            Assert.That.IsTrue(Tree.MemberAccesses.Single(access => access.Name == "Today").Is<DateTime>(),
                               because: "without names any member of the type counts, the qualified name included",
                               fix: "Check MemberAccess.Is without names");
        }

        [TestMethod]
        public void The_Argument_List_Is_Passed_On_As_Written()
        {
            var delay = Tree.Invocations.Single(call => call.Name == "Delay");

            Assert.That.AreEqual("5, cancellationToken: token",
                                 $"{delay.ArgumentList}",
                                 because: "a fix passes the arguments on unchanged, names included, and a part writes its code into a string",
                                 fix: "Check Invocation.ArgumentList and CodePart.ToString");

            Assert.That.AreEqual(delay.Location.StartLine,
                                 delay.ArgumentList.Location.StartLine,
                                 because: "the argument list has its own location, on the line of the call",
                                 fix: "Check DeclarationSpans.ArgumentsOf");

            Assert.That.AreEqual(string.Empty,
                                 Tree.Invocations.Single(call => call.Name == "Yield").ArgumentList.SourceCode,
                                 because: "a call without arguments has an empty argument list",
                                 fix: "Check DeclarationSpans.ArgumentsOf for no arguments");
        }

        [TestMethod]
        public void An_Attribute_Passes_Its_Arguments_On_As_Written()
        {
            var tree = ParseCode("""
                                 public class Order
                                 {
                                     [Length(1, 63, ErrorMessage = "too long")]
                                     [Required]
                                     [Obsolete()]
                                     public string Name { get; init; }
                                 }
                                 """);

            var attributes = tree.Properties.Single().Attributes;

            Assert.That.AreEqual("[MaxCount(1, 63, ErrorMessage = \"too long\")]",
                                 $"[MaxCount({attributes[0].ArgumentList})]",
                                 because: "a fix that swaps the attribute passes positional and named arguments on unchanged",
                                 fix: "Check Attribute.ArgumentList and DeclarationSpans.ArgumentsOf");

            Assert.That.AreEqual(attributes[0].Location.StartLine,
                                 attributes[0].ArgumentList.Location.StartLine,
                                 because: "the argument list has its own location, on the line of the attribute",
                                 fix: "Check DeclarationSpans.ArgumentsOf for an attribute");

            Assert.That.AreEqual(["", ""],
                                 attributes.Skip(1).Select(attribute => attribute.ArgumentList.SourceCode),
                                 because: "an attribute without parentheses and one with empty parentheses both have no arguments",
                                 fix: "Check DeclarationSpans.ArgumentsOf without an argument list");
        }

        [TestMethod]
        public void Every_Member_With_A_Body_Says_Whether_It_Is_Async_Or_Returns_A_Task()
        {
            var synchronous = Tree.MembersWithBody.Where(member => !member.IsAsync && !member.ReturnsTask).Select(member => member.Name);

            Assert.That.AreEqual(["Short", "Global", "Foreign", "OnVariable", "Clock", "Worker", "get"],
                                 synchronous,
                                 because: "a constructor and an accessor declare no return type and so return no task, Later returns one and Run is async",
                                 fix: "Check MemberWithBody.ReturnType and ReturnsTask");

            Assert.That.AreEqual(TypeReference.None,
                                 Tree.Constructors.Single().ReturnType,
                                 because: "a constructor declares no return type",
                                 fix: "Leave MemberWithBody.ReturnType at TypeReference.None");
        }
    }
}
