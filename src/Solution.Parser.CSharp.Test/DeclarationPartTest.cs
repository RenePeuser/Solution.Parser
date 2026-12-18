using System.Linq;
using AspNetCore.Simple.MsTest.Sdk;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using static Solution.Parser.CSharp.Test.ParseHelper;

namespace Solution.Parser.CSharp.Test
{
    /// <summary>
    /// A finding that quotes a part of a declaration (the signature, the name, one call of a chain) has to
    /// point at that part, not at the whole declaration with its attributes and body.
    /// </summary>
    [TestClass]
    public class DeclarationPartTest
    {
        private static readonly CSharpSyntaxTree Tree = ParseCode("""
                                                                  namespace Shop;

                                                                  /// <summary>Docs</summary>
                                                                  [Obsolete]
                                                                  public sealed class UsersEndpoint<T> : IEndpoint where T : class
                                                                  {
                                                                      [Required]
                                                                      public string Name { get; init; } = "";

                                                                      private readonly int _a = 1, _b;

                                                                      [HttpGet]
                                                                      public async Task<User> GetAsync(Guid id,
                                                                                                       CancellationToken token)
                                                                      {
                                                                          var user = app.MapGet("/", () => 1)
                                                                                        .Produces<User>(401)
                                                                                        .WithName("x");
                                                                          var name = this._client!.GetName();
                                                                          var trimmed = Load()?.Split("=").Last().Replace("a", "b")?.Trim();
                                                                          return user;
                                                                      }

                                                                      public UsersEndpoint(int a) { }

                                                                      public int this[int index] => index;
                                                                  }

                                                                  public record Person(string Name, int Age);
                                                                  """);

        private static Class Endpoint => Tree.Classes.Single();

        [TestMethod]
        public void A_Type_Header_Ends_With_Its_Name_And_Type_Parameters()
        {
            Assert.That.AreEqual("public sealed class UsersEndpoint<T>", Endpoint.Header.SourceCode,
                                 because: "attributes, documentation, base list and constraints are no part of the header",
                                 fix: "Span from the first modifier to the end of the type parameter list");

            Assert.That.AreEqual(5, Endpoint.Header.Location.StartLine,
                                 because: "the header sits on the line after the attribute",
                                 fix: "Start the span after the attribute lists");

            Assert.That.AreEqual("UsersEndpoint", Endpoint.Identifier.SourceCode,
                                 because: "the identifier is the name alone",
                                 fix: "Take the identifier token");

            Assert.That.AreEqual(21, Endpoint.Identifier.Location.StartColumn,
                                 because: "a finding about the name points at the name",
                                 fix: "Compute the location of the identifier token");
        }

        [TestMethod]
        public void A_Method_Header_Is_Its_Signature_Over_Several_Lines()
        {
            var method = Endpoint.Methods.Single();

            Assert.That.AreEqual("public async Task<User> GetAsync(Guid id,\n                                     CancellationToken token)",
                                 method.Header.SourceCode.ReplaceLineEndings("\n"),
                                 because: "the signature runs to the end of the parameter list, wherever it wraps",
                                 fix: "End the header of a method at its parameter list");

            Assert.That.AreEqual((13, 14), (method.Header.Location.StartLine, method.Header.Location.EndLine),
                                 because: "the location covers exactly the signature",
                                 fix: "Compute start and end of the header span");

            Assert.That.AreEqual("GetAsync", method.Identifier.SourceCode,
                                 because: "the identifier of a method is its name",
                                 fix: "Take MethodDeclarationSyntax.Identifier");
        }

        [TestMethod]
        public void Properties_Fields_Constructors_And_Indexers_Have_Headers()
        {
            Assert.That.AreEqual("public string Name", Endpoint.Properties.Single(p => p.Name == "Name").Header.SourceCode,
                                 because: "a property header stops before its accessors and initializer",
                                 fix: "End the header of a property at its identifier");

            Assert.That.AreEqual(["private readonly int _a", "private readonly int _a = 1, _b"],
                                         Endpoint.Fields.Select(f => f.Header.SourceCode),
                                         because: "each field of a multi variable declaration ends at its own name",
                                         fix: "End the header of a field at its variable");

            Assert.That.AreEqual(["_a", "_b"], Endpoint.Fields.Select(f => f.Identifier.SourceCode),
                                         because: "each field has its own name",
                                         fix: "Take the identifier of the variable declarator");

            Assert.That.AreEqual("public UsersEndpoint(int a)", Endpoint.Constructors.Single().Header.SourceCode,
                                 because: "a constructor header is its signature",
                                 fix: "End the header of a constructor at its parameter list");

            var person = Tree.Records.Single();

            Assert.That.AreEqual("Person(string Name, int Age)", person.Constructors.Single().Header.SourceCode,
                                 because: "a primary constructor is the name with its parameter list",
                                 fix: "Span the type identifier and the parameter list");

            Assert.That.AreEqual("Age", person.Properties.Single(p => p.Name == "Age").Identifier.SourceCode,
                                 because: "a positional property is named by its parameter",
                                 fix: "Take the identifier of the parameter");
        }

        [TestMethod]
        public void A_Chained_Call_Has_Its_Own_Segment()
        {
            var calls = Endpoint.Methods.Single().Invocations;

            Assert.That.AreEqual(".Produces<User>(401)", calls.Single(c => c.Name == "Produces").Segment.SourceCode,
                                 because: "a fix replaces exactly this call of the chain",
                                 fix: "Start the segment at the dot after the receiving call");

            Assert.That.AreEqual(17, calls.Single(c => c.Name == "Produces").Segment.Location.StartLine,
                                 because: "the call sits on its own line of the chain",
                                 fix: "Compute the location of the segment span");

            Assert.That.AreEqual("app.MapGet(\"/\", () => 1)", calls.Single(c => c.Name == "MapGet").Segment.SourceCode,
                                 because: "a call that is not made on another call is its own segment",
                                 fix: "Start the segment at the call when its receiver is no call");

            Assert.That.AreEqual("WithName", calls.Single(c => c.Name == "WithName").Identifier.SourceCode,
                                 because: "the identifier of a call is the method name",
                                 fix: "Take the name of the member access");
        }

        [TestMethod]
        public void A_Call_After_A_Conditional_Access_Belongs_To_Its_Own_Question_Mark()
        {
            var calls = Endpoint.Methods.Single().Invocations;

            Assert.That.AreEqual("?.Split(\"=\")", calls.Single(c => c.Name == "Split").Segment.SourceCode,
                                 because: "the .Split binds to the first ?., not to the nearer one around it",
                                 fix: "Take the conditional access whose WhenNotNull holds the binding");

            Assert.That.AreEqual("?.Trim()", calls.Single(c => c.Name == "Trim").Segment.SourceCode,
                                 because: "the second ?. is made on the Replace call",
                                 fix: "Start the segment at the question mark of the conditional access");
        }

        [TestMethod]
        public void The_Receiver_Name_Is_The_Name_A_Call_Is_Made_On()
        {
            var calls = Endpoint.Methods.Single().Invocations;

            Assert.That.AreEqual("_client", calls.Single(c => c.Name == "GetName").ReceiverName,
                                 because: "this. and ! are no part of the name",
                                 fix: "Take the last segment of the target without ! and ?");

            Assert.That.AreEqual("app", calls.Single(c => c.Name == "MapGet").ReceiverName,
                                 because: "a call on a variable is made on its name",
                                 fix: "Take the target itself when it is a plain name");

            Assert.That.IsNull(calls.Single(c => c.Name == "Produces").ReceiverName,
                               because: "a call on a call result is made on no name",
                               fix: "Return null when the target ends with a call");
        }

        [TestMethod]
        public void A_Parameter_Header_Leaves_Out_Attributes_And_The_Default_Value()
        {
            var parameters = ParseCode("""
                                       public class Orders
                                       {
                                           public void Add([Required] DateTime created, this string value, int count = 3, params int[] items) { }
                                       }
                                       """).Methods.Single().Parameters;

            Assert.That.AreEqual(["DateTime created", "this string value", "int count", "params int[] items"],
                                 parameters.Select(p => p.Header.SourceCode),
                                 because: "the header is the parameter from its first modifier or type to its name",
                                 fix: "Check DeclarationSpans for a ParameterSyntax");

            Assert.That.AreEqual((3, 32, 3, 48),
                                 (parameters[0].Header.Location.StartLine, parameters[0].Header.Location.StartColumn, parameters[0].Header.Location.EndLine, parameters[0].Header.Location.EndColumn),
                                 because: "a finding about a parameter points at exactly the code it quotes",
                                 fix: "Compute the location of the header span");
        }

        [TestMethod]
        public void A_Namespace_Declaration_Is_A_Part_With_Its_Own_Location()
        {
            var blocks = ParseCode("""
                                   namespace Shop.Orders
                                   {
                                       public class A { }
                                   }
                                   """);

            var fileScoped = ParseCode("""
                                       namespace Shop;

                                       public class B { }

                                       public class C { }
                                       """);

            Assert.That.AreEqual("namespace Shop.Orders", blocks.Classes.Single().Namespace.Declaration.SourceCode,
                                 because: "the declaration is the keyword and the name, the body left out",
                                 fix: "Span from the namespace keyword to the end of the name");

            Assert.That.AreEqual("namespace Shop", fileScoped.Classes.First().Namespace.Declaration.SourceCode,
                                 because: "a file scoped namespace leaves out its semicolon",
                                 fix: "End the span at the name, not at the semicolon");

            Assert.That.AreEqual((1, 1, 1, 15), (fileScoped.Namespace.Declaration.Location.StartLine, fileScoped.Namespace.Declaration.Location.StartColumn,
                                                 fileScoped.Namespace.Declaration.Location.EndLine, fileScoped.Namespace.Declaration.Location.EndColumn),
                                 because: "a finding about the namespace points at exactly that code",
                                 fix: "Compute the location of the declaration span");

            Assert.That.AreEqual(string.Empty, ParseCode("public class D { }").Classes.Single().Namespace.Declaration.SourceCode,
                                 because: "code in no namespace has no declaration",
                                 fix: "Return an empty part when no namespace encloses the declaration");
        }

        [TestMethod]
        public void A_Call_On_A_Member_Of_A_Type_Is_Found_By_The_Type()
        {
            var calls = ParseCode("""
                                  public class Worker
                                  {
                                      public void Run(System.IO.TextWriter writer)
                                      {
                                          Console.Out.WriteLine("a");
                                          System.Console.Error.Write("b");
                                          Console.WriteLine("c");
                                          writer.WriteLine("d");
                                          Other.Out.WriteLine("e");
                                      }
                                  }
                                  """).Methods.Single().Invocations;

            Assert.That.AreEqual(["WriteLine", "Write"],
                                 calls.Where(call => call.CallsOnMemberOf(typeof(System.Console))).Select(call => call.Name),
                                 because: "Console.Out and Console.Error are members of Console; Console.WriteLine is a call on the type itself, a writer and Other.Out are not",
                                 fix: "Match the part of the target before the last dot against the type");

            Assert.That.AreEqual(1, calls.Count(call => call.CallsOnMemberOf(typeof(System.Console), "Write")),
                                 because: "names narrow the call like in Calls",
                                 fix: "Check the name against Invocation.Name");
        }
    }
}
