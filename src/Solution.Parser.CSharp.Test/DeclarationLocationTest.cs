using System.Collections.Generic;
using System.Linq;
using AspNetCore.Simple.MsTest.Sdk;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using static Solution.Parser.CSharp.Test.ParseHelper;

namespace Solution.Parser.CSharp.Test
{
    /// <summary>
    /// Location and SourceCode of a field or a local variable describe the same text, like for every other element:
    /// a finding that shows SourceCode and points at Location quotes exactly the code at that place, and a fix that
    /// replaces the span with new code replaces exactly what it showed.
    /// </summary>
    [TestClass]
    public class DeclarationLocationTest
    {
        private const string Fields = """
                                      public class Holder
                                      {
                                          private int _count;

                                          [Obsolete("old")]
                                          private static readonly string Name = "x";

                                          private int _a, _b = 2;
                                      }
                                      """;

        private const string Body = """
                                    public class Holder
                                    {
                                        public async Task Go(object input, Dictionary<string, int> pairs, int[] items)
                                        {
                                            var count = 3;
                                            int a = 1, b = 2;
                                            using var stream = Open();
                                            using (var reader = Open())
                                            {
                                            }

                                            for (var i = 0; i < items.Length; i++)
                                            {
                                            }

                                            foreach (var item in items)
                                            {
                                            }

                                            foreach (var (key, value) in pairs)
                                            {
                                            }

                                            try
                                            {
                                            }
                                            catch (InvalidOperationException exception)
                                            {
                                            }

                                            int.TryParse("1", out var parsed);

                                            if (input is string text)
                                            {
                                            }

                                            var (left, right) = (1, 2);
                                        }
                                    }
                                    """;

        [TestMethod]
        public void Field_Location_Is_The_Text_Of_Its_SourceCode()
        {
            var fields = ParseCode(Fields).Classes.Single().Fields;

            Assert.That.AreEqual(fields.Select(field => field.SourceCode),
                                         fields.Select(field => TextAt(Fields, field.Location)),
                                         because: "Location must be the place of the text SourceCode quotes, attributes included",
                                         fix: "Give a field the location of its FieldDeclarationSyntax, not of its declarator");
        }

        [TestMethod]
        public void Fields_Of_One_Declaration_Share_The_Location_Of_The_Declaration()
        {
            var fields = ParseCode(Fields).Classes.Single().Fields.Where(field => field.IsPartOfMultiVariableDeclaration).ToList();

            Assert.That.AreEqual(["_a", "_b"],
                                         fields.Select(field => field.Name),
                                         because: "'private int _a, _b = 2;' still reports one field per variable",
                                         fix: "Create one Field per VariableDeclaratorSyntax");

            Assert.That.AreEqual("private int _a, _b = 2;",
                                 TextAt(Fields, fields[1].Location),
                                 because: "both fields quote the whole declaration, so both point at it; Name tells them apart",
                                 fix: "Use the location of the FieldDeclarationSyntax for every field of it");
        }

        [TestMethod]
        public void Local_Variable_Location_Is_The_Text_Of_Its_SourceCode()
        {
            var variables = ParseCode(Body).Classes.Single().Methods.Single().LocalVariables;

            Assert.That.AreEqual(variables.Select(variable => $"{variable.Name}: {variable.SourceCode}"),
                                         variables.Select(variable => $"{variable.Name}: {TextAt(Body, variable.Location)}"),
                                         because: "for every kind of variable Location must be the place of the text SourceCode quotes",
                                         fix: "Give the variable the location of the node or span its SourceCode is cut from");
        }

        [TestMethod]
        public void Local_Variables_Point_At_The_Declaration_Not_At_The_Name()
        {
            var variables = ParseCode(Body).Classes.Single().Methods.Single().LocalVariables.ToDictionary(variable => variable.Name);

            var expected = new Dictionary<string, string>
            {
                ["count"] = "var count = 3;",
                ["b"] = "int a = 1, b = 2;",
                ["stream"] = "using var stream = Open();",
                ["reader"] = "var reader = Open()",
                ["i"] = "var i = 0",
                ["item"] = "var item",
                ["value"] = "var (key, value)",
                ["exception"] = "InvalidOperationException exception",
                ["parsed"] = "var parsed",
                ["text"] = "string text",
                ["right"] = "var (left, right)"
            };

            Assert.That.AreEqual(expected.Select(pair => $"{pair.Key}: {pair.Value}"),
                                         expected.Keys.Select(name => $"{name}: {TextAt(Body, variables[name].Location)}"),
                                         because: "a finding on a variable points at what the variable's SourceCode shows",
                                         fix: "Check the location per LocalVariableKind in LocalVariableExtensions");
        }

        [TestMethod]
        public void Statements_Still_Hold_Their_Own_Variables()
        {
            var method = ParseCode(Body).Classes.Single().Methods.Single();

            var declaration = method.AllStatements.OfType<LocalDeclarationStatement>().Single(statement => statement.SourceCode.StartsWith("int a", System.StringComparison.Ordinal));
            var forEach = method.ForEachLoops.First();
            var usingStatement = method.UsingStatements.Single();

            var expected = new
            {
                Declaration = "a, b",
                ForEach = "item",
                Using = "reader"
            };

            var current = new
            {
                Declaration = string.Join(", ", declaration.Variables.Select(variable => variable.Name)),
                ForEach = string.Join(", ", forEach.Variables.Select(variable => variable.Name)),
                Using = string.Join(", ", usingStatement.Variables.Select(variable => variable.Name))
            };

            Assert.That.AreEqual(expected, current,
                                 because: "two variables now share one location, so the body index must not use it to tell them apart",
                                 fix: "Order and find the variables of a statement by LocalVariable.NameStart in StatementBuilder");
        }

        private static string TextAt(string code,
                                     CodeLocation location)
        {
            return code.Substring(location.SpanStart, location.SpanLength);
        }
    }
}
