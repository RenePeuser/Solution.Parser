using System;
using System.Collections.Immutable;
using System.Linq;
using System.Net.Http;
using AspNetCore.Simple.MsTest.Sdk;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using static Solution.Parser.CSharp.Test.ParseHelper;

namespace Solution.Parser.CSharp.Test
{
    /// <summary>
    /// What rule packs kept writing by hand: the names of a type in a file, typed type arguments, a type
    /// named in an expression, constants, tests, implementations through the files, comments.
    /// </summary>
    [TestClass]
    public class RuleShortcutTest
    {
        private static readonly CSharpSyntaxTree Tree = ParseCode("""
                                                                  namespace Shop;

                                                                  public interface IRule { }
                                                                  public interface IRecordsRule : IRule { }
                                                                  public abstract class RuleBase : IRecordsRule { }
                                                                  public sealed class NameRule : RuleBase { }
                                                                  public sealed class Unrelated : IDisposable { }

                                                                  [TestClass]
                                                                  public class CartTests
                                                                  {
                                                                      private readonly HttpClient _client;

                                                                      public CartTests(HttpClient client, IClock clock) { }

                                                                      [TestMethod]
                                                                      public void Saves() { }

                                                                      [Fact]
                                                                      public void Loads(System.Net.Http.HttpClient other)
                                                                      {
                                                                          HttpClient local = Create();
                                                                          var now = DateTime.Now;
                                                                          var utc = global::System.DateTimeOffset.UtcNow;
                                                                          var empty = string.Empty;
                                                                          var flags = 0x0C00 | 0x3000;
                                                                          var shifted = (1 << 4) + 2;
                                                                          var text = "a" + "b";
                                                                          var unknown = Max + 1;
                                                                          var map = new Dictionary<string, string> { { "k", "v" }, ["x"] = "y" };
                                                                          client.Produces<User>(200);
                                                                          try { Run(); }
                                                                          catch (Exception)
                                                                          {
                                                                              // ignored on purpose
                                                                          }
                                                                          /* block */ Run(); // TODO remove
                                                                      }
                                                                  }

                                                                  public class Plain { }
                                                                  """);

        private static Method Loads => Tree.Methods.Single(m => m.Name == "Loads");

        [TestMethod]
        public void The_Names_Of_A_Type_Are_Found_Across_Parameters_Fields_And_Locals()
        {
            Assert.That.AreEqual(["_client", "client", "local", "other"],
                                         Tree.NamesOfType<HttpClient>().Order(StringComparer.Ordinal),
                                         because: "parameters of constructors and methods, fields and locals all stand for a value of the type",
                                         fix: "Collect parameters, fields, properties and locals into NamedValues");

            Assert.That.AreEqual(NamedValueKind.Field, Tree.NamedValues.Single(v => v.Name == "_client").Kind,
                                 because: "a rule may treat a field differently from a parameter",
                                 fix: "Keep the kind of each named value");
        }

        [TestMethod]
        public void Type_Arguments_And_Attributes_Are_Typed()
        {
            var produces = Loads.Invocations.Single(c => c.Name == "Produces");

            Assert.That.IsTrue(produces.TypeArgumentTypes.Single().Is("User"),
                               because: "a rule asks a type argument what type it is",
                               fix: "Build TypeArgumentTypes from the generic name");

            Assert.That.AreEqual("TestClass", Tree.Classes.Single(c => c.Name == "CartTests").Attributes.Single().TypeReference.Name,
                                 because: "an attribute names its class like any other type",
                                 fix: "Build the TypeReference of the attribute name");
        }

        [TestMethod]
        public void An_Expression_Knows_Which_Type_It_Names()
        {
            Expression TargetOf(string variable)
            {
                return Loads.LocalVariables.Single(v => v.Name == variable).InitializerExpression!.Target!;
            }

            Assert.That.IsTrue(TargetOf("now").IsTypeNameOf<DateTime>(),
                               because: "DateTime in DateTime.Now names the type",
                               fix: "Parse the expression as type name and match it");

            Assert.That.IsTrue(TargetOf("utc").IsTypeNameOf<DateTimeOffset>(),
                               because: "global:: and the namespace are spellings of the same type",
                               fix: "Drop global:: before matching");

            Assert.That.IsTrue(TargetOf("empty").IsTypeNameOf<string>(),
                               because: "a keyword equals its framework name",
                               fix: "Let TypeReference.Is compare keyword and framework name");

            Assert.That.IsFalse(TargetOf("now").IsTypeNameOf<DateTimeOffset>(),
                                because: "DateTime is not DateTimeOffset",
                                fix: "Compare the whole name");
        }

        [TestMethod]
        public void Constant_Expressions_Of_Literals_Are_Folded()
        {
            object? ValueOf(string variable)
            {
                return Loads.LocalVariables.Single(v => v.Name == variable).InitializerExpression!.ConstantValue;
            }

            Assert.That.AreEqual(15360L, ValueOf("flags"),
                                          because: "0x0C00 | 0x3000 is a constant the compiler computes",
                                          fix: "Fold | over integer literals");

            Assert.That.AreEqual(18L, ValueOf("shifted"),
                                          because: "parentheses, << and + fold too",
                                          fix: "Fold nested binary expressions");

            Assert.That.AreEqual("ab", ValueOf("text"),
                                          because: "string concatenation of literals is constant",
                                          fix: "Concatenate string literals");

            Assert.That.IsNull(ValueOf("unknown"),
                               because: "a name needs symbols to be folded",
                               fix: "Return null as soon as a part is no literal");
        }

        [TestMethod]
        public void Collection_Initializer_Elements_Are_Part_Of_The_Expression_Tree()
        {
            var map = Loads.LocalVariables.Single(v => v.Name == "map").InitializerExpression!;

            Assert.That.AreEqual(ExpressionKind.ElementInitializer, map.Elements[0].Kind,
                                 because: "{ \"k\", \"v\" } is one Add of the initializer",
                                 fix: "Classify InitializerExpressionSyntax as ElementInitializer");

            Assert.That.AreEqual(["k", "v"], map.Elements[0].Elements.Select(e => e.StringValue!),
                                         because: "a rule reads the key of a dictionary initializer",
                                         fix: "Keep the expressions of the element initializer");

            Assert.That.AreEqual("x", map.Elements[1].Left!.Arguments.Single().StringValue,
                                 because: "[\"x\"] = \"y\" assigns to an element access with the key as argument",
                                 fix: "Classify ImplicitElementAccessSyntax as ElementAccess");
        }

        [TestMethod]
        public void Tests_Of_Every_Framework_Are_Recognized()
        {
            Assert.That.AreEqual(["Saves", "Loads"], Tree.Methods.Where(m => m.IsTest).Select(m => m.Name),
                                         because: "[TestMethod] and [Fact] both mark a test",
                                         fix: "Match the test attributes of MSTest, xUnit and NUnit");

            Assert.That.AreEqual(["CartTests"], Tree.Classes.Where(c => c.IsTestClass).Select(c => c.Name),
                                         because: "a class with [TestClass] or with test methods holds tests",
                                         fix: "Ask the class attributes and its methods");
        }

        [TestMethod]
        public void Implementations_Are_Followed_Through_The_Files()
        {
            var trees = ImmutableList.Create(Tree);

            Assert.That.AreEqual(["IRecordsRule", "RuleBase", "NameRule"],
                                         trees.TypesImplementing("IRule").Select(t => t.Name),
                                         because: "an interface extending IRule and classes deriving from an implementation implement it too",
                                         fix: "Follow the base lists until no new type is found");
        }

        [TestMethod]
        public void Comments_Are_Reported_With_Their_Text()
        {
            Assert.That.AreEqual(["ignored on purpose", "block", "TODO remove"],
                                         Tree.Comments.Select(c => c.Text),
                                         because: "a rule reads what a comment says, without its markers",
                                         fix: "Collect the comment trivia of the file");

            var @catch = Loads.TryStatements.Single().Catches.Single();

            Assert.That.AreEqual(["ignored on purpose"], Tree.CommentsIn(@catch).Select(c => c.Text),
                                         because: "the comment inside the catch explains why it is empty",
                                         fix: "Filter the comments by the span of the element");

            Assert.That.IsTrue(Tree.Comments.Last().IsTodo,
                               because: "a TODO is a comment a rule may report",
                               fix: "Recognize TODO, FIXME and HACK");
        }

        [TestMethod]
        public void A_Location_Contains_The_Locations_Inside_It()
        {
            var run = Loads.Invocations.First(c => c.Name == "Run");

            Assert.That.IsTrue(Loads.Location.Contains(run.Location),
                               because: "a call sits inside its method",
                               fix: "Compare the spans of the same file");

            Assert.That.IsFalse(run.Location.Contains(Loads.Location),
                                because: "a method does not sit inside one of its calls",
                                fix: "Check both ends of the span");
        }
    }
}
