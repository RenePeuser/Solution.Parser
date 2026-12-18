using System.Linq;
using AspNetCore.Simple.MsTest.Sdk;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using static Solution.Parser.CSharp.Test.ParseHelper;

namespace Solution.Parser.CSharp.Test
{
    /// <summary>
    /// A finding about a lock, a switch or a using points at its head, not at the whole body, and quotes exactly
    /// the code it points at.
    /// </summary>
    [TestClass]
    public class StatementHeaderTest
    {
        private static readonly CSharpSyntaxTree Tree = ParseCode("""
                                                                  public class Worker
                                                                  {
                                                                      private readonly object _sync = new();

                                                                      public async Task Run(int[] items, State state)
                                                                      {
                                                                          lock (_sync)
                                                                          {
                                                                              Go();
                                                                          }

                                                                          switch (state)
                                                                          {
                                                                              case State.On: break;
                                                                          }

                                                                          using (var client = new HttpClient())
                                                                          {
                                                                          }

                                                                          if (items.Length > 0) Go();

                                                                          await foreach (var item in Read())
                                                                          {
                                                                          }

                                                                          for (var i = 0; i < 3; i++) { }

                                                                          try { Go(); } finally { }

                                                                          do { } while (false);

                                                                          return;
                                                                      }
                                                                  }
                                                                  """);

        [TestMethod]
        public void A_Statement_With_A_Body_Has_Its_Head_As_Header()
        {
            var run = Tree.Methods.Single();

            Assert.That.AreEqual(["lock (_sync)",
                                  "switch (state)",
                                  "using (var client = new HttpClient())",
                                  "if (items.Length > 0)",
                                  "await foreach (var item in Read())",
                                  "for (var i = 0; i < 3; i++)",
                                  "try",
                                  "do"],
                                 run.BodyStatements.Where(statement => statement.Kind != StatementKind.Return).Select(statement => statement.Header.SourceCode),
                                 because: "the header runs from the first keyword up to the body",
                                 fix: "Check StatementSpans.HeaderOf");
        }

        [TestMethod]
        public void The_Header_Has_The_Location_Of_Its_Code()
        {
            var header = Tree.Methods.Single().LockStatements.Single().Header;

            Assert.That.AreEqual((7, 9, 7, 21),
                                 (header.Location.StartLine, header.Location.StartColumn, header.Location.EndLine, header.Location.EndColumn),
                                 because: "a finding's location must be exactly the code it quotes, the body left out",
                                 fix: "Check Statement.Header and CodePart.Of");
        }

        [TestMethod]
        public void A_Switch_Expression_Has_Its_Subject_And_Keyword_As_Header()
        {
            var tree = ParseCode("""
                                 public class Prices
                                 {
                                     public int Of(Order order) => order.State switch
                                     {
                                         State.On => 1,
                                         _ => 0
                                     };
                                 }
                                 """);

            Assert.That.AreEqual("order.State switch",
                                 tree.Methods.Single().SwitchExpressions.Single().Header.SourceCode,
                                 because: "the head of a switch expression runs up to its arms, like switch (x) for the statement",
                                 fix: "Check StatementSpans.HeaderOf for a switch expression");
        }

        [TestMethod]
        public void A_Statement_Without_A_Body_Is_Its_Own_Header()
        {
            var statement = Tree.Methods.Single().Returns.Single();

            Assert.That.AreEqual((statement.SourceCode, statement.Location),
                                 (statement.Header.SourceCode, statement.Header.Location),
                                 because: "a return has no head of its own, so the whole statement stands for it",
                                 fix: "Check the fallback of StatementSpans.HeaderOf");
        }
    }
}
