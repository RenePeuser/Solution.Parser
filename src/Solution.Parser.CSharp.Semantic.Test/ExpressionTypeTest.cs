using System;
using System.Linq;
using AspNetCore.Simple.MsTest.Sdk;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Solution.Parser.CSharp.Semantic.Test
{
    /// <summary>
    /// The type of the value of any expression, as the compiler sees it, next to IsTypeNameOf, which only knows
    /// the written name of a type.
    /// </summary>
    [TestClass]
    public class ExpressionTypeTest
    {
        private const string Fix = "Check ExpressionTypeResolver, it finds the node by the span of the expression";

        private const string Code = """
                                    using System;

                                    public record Order(DateTime Created, DateTimeOffset Shipped);

                                    public class Service
                                    {
                                        public void Run(Order order, DateTime due)
                                        {
                                            var stamp = order.Created;
                                            var later = stamp.AddDays(1);
                                            Console.WriteLine(order.Shipped);
                                            Check(due, DateTime.Now);
                                        }

                                        private static void Check(DateTime first, DateTime second) { }
                                    }
                                    """;

        private static readonly CSharpSyntaxTree Tree = CodeBase.FromSource(Code).WithSymbols().AllTrees.Single();

        private static readonly MemberWithBody Run = Tree.MembersWithBody.Single(member => member.Name == "Run");

        private static Expression Written(string sourceCode)
        {
            return Run.AllExpressions.First(expression => expression.SourceCode == sourceCode);
        }

        [TestMethod]
        public void The_Value_Of_A_Member_Access_Has_The_Type_Of_The_Member()
        {
            Assert.That.IsTrue(Written("order.Created").Is<DateTime>(),
                               because: "Created is declared as DateTime, which only the compiler knows at the place it is read",
                               fix: Fix);

            Assert.That.IsFalse(Written("order.Shipped").Is<DateTime>(),
                                because: "Shipped is a DateTimeOffset",
                                fix: Fix);

            Assert.That.AreEqual("DateTimeOffset",
                                 Written("order.Shipped").Type?.Name,
                                 because: "Type gives the type taken apart, like TypeReference elsewhere",
                                 fix: Fix);
        }

        [TestMethod]
        public void Locals_Parameters_And_Calls_Have_Their_Type()
        {
            Assert.That.IsTrue(Written("stamp").Is<DateTime>(), because: "a local declared with var has the type of its initializer", fix: Fix);
            Assert.That.IsTrue(Written("due").Is<DateTime>(), because: "a parameter has its declared type", fix: Fix);
            Assert.That.IsTrue(Written("stamp.AddDays(1)").Is("DateTime"), because: "a call has the type it returns, also asked by name", fix: Fix);
        }

        [TestMethod]
        public void An_Argument_Of_A_Call_Has_Its_Type_Too()
        {
            var argument = Tree.Invocations.Single(call => call.Name == "Check").Arguments[0].ValueExpression!;

            Assert.That.IsTrue(argument.Is<DateTime>(),
                               because: "the argument is another instance than the expression of its statement, and still belongs to the code base",
                               fix: "Check SemanticRegistry.TryGet(Expression), it goes by the file");
        }

        [TestMethod]
        public void The_Written_Name_Of_A_Type_Is_No_Value_Of_It()
        {
            var now = Written("DateTime.Now");

            Assert.That.IsTrue(now.Target!.IsTypeNameOf<DateTime>() && now.Is<DateTime>(),
                               because: "DateTime left of the dot is the name of the type, DateTime.Now is a value of it",
                               fix: "Keep IsTypeNameOf about the name and Is<T> about the value");

            Assert.That.IsFalse(Written("order.Created").IsTypeNameOf<DateTime>(),
                                because: "a value of the type is no written name of it",
                                fix: "Keep IsTypeNameOf about the name");
        }

        [TestMethod]
        public void Without_Symbols_The_Type_Is_Not_Guessed()
        {
            var expression = CodeBase.FromSource(Code).AllTrees.Single().MembersWithBody.Single(member => member.Name == "Run")
                                     .AllExpressions.First(e => e.SourceCode == "order.Created");

            Assert.That.Throws<InvalidOperationException>(() => expression.Is<DateTime>(),
                                                         because: "the syntax alone cannot know the type, so it says so rather than answer false",
                                                         fix: "Throw SymbolsNotLoaded when the file belongs to no code base with symbols");
        }
    }
}
