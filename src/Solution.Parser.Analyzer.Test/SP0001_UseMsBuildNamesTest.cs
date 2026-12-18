using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Solution.Parser.Analyzer.Test
{
    [TestClass]
    public class SP0001_UseMsBuildNamesTest
    {
        private static readonly string[] BothConstants = ["Use MsBuildNames.Attribute.Project", "Use MsBuildNames.Element.Project"];

        // The real API (MsBuildFile, ItemsOf, Property, MetadataOf, Find) and one method of its own with two kinds.
        private static string Source(string body)
        {
            return $$"""
                     using System.IO;
                     using Solution.Parser.Project;

                     class Demo
                     {
                         static void Take([MsBuildName(MsBuildNameKind.Element | MsBuildNameKind.Attribute)] string name) { }
                         static void Unmarked(string name) { }

                         void Run(MsBuildFile file, MsBuildItem item, DirectoryInfo directory)
                         {
                             {{body}}
                         }
                     }
                     """;
        }

        [TestMethod]
        public async Task A_Literal_For_An_Item_Type_Is_Reported()
        {
            var diagnostics = await AnalyzerHarness.DiagnosticsAsync(Source("""file.ItemsOf("PackageReference");"""));

            Assert.AreEqual("SP0001", diagnostics.Single().Id);
            StringAssert.Contains(diagnostics.Single().GetMessage(), "MsBuildNames.Item.PackageReference");
        }

        [TestMethod]
        [DataRow("""file.Property("Nullable");""")]
        [DataRow("""item.MetadataOf("Version");""")]
        [DataRow("""MsBuildFile.Find("Directory.Build.props", directory);""")]
        public async Task Every_Marked_Method_Of_The_Api_Is_Covered(string body)
        {
            var diagnostics = await AnalyzerHarness.DiagnosticsAsync(Source(body));

            Assert.AreEqual(1, diagnostics.Length);
        }

        [TestMethod]
        [DataRow("""file.ItemsOf(MsBuildNames.Item.PackageReference);""", DisplayName = "a constant")]
        [DataRow("""file.ItemsOf("Whatever");""", DisplayName = "a name without constant")]
        [DataRow("""file.ItemsOf("Nullable");""", DisplayName = "a constant of another kind")]
        [DataRow("""Unmarked("PackageReference");""", DisplayName = "a parameter that is not marked")]
        public async Task Nothing_Else_Is_Reported(string body)
        {
            var diagnostics = await AnalyzerHarness.DiagnosticsAsync(Source(body));

            Assert.IsEmpty(diagnostics);
        }

        [TestMethod]
        public async Task The_Fix_Replaces_The_Literal_By_The_Constant()
        {
            var fixedSource = await AnalyzerHarness.FixAsync(Source("""file.ItemsOf("PackageReference");"""), "Use MsBuildNames.Item.PackageReference");

            StringAssert.Contains(fixedSource, "file.ItemsOf(MsBuildNames.Item.PackageReference);");
        }

        [TestMethod]
        public async Task A_Name_Of_Two_Kinds_Offers_Both_Constants()
        {
            var titles = await AnalyzerHarness.FixTitlesAsync(Source("""Take("Project");"""));

            CollectionAssert.AreEquivalent(BothConstants, titles.ToList());
        }

        [TestMethod]
        public async Task The_Fix_Does_Not_Repeat_A_Using_That_Is_There()
        {
            var fixedSource = await AnalyzerHarness.FixAsync(Source("""file.ItemsOf("PackageReference");"""), "Use MsBuildNames.Item.PackageReference");

            Assert.AreEqual(1, fixedSource.Split(["using Solution.Parser.Project;"], System.StringSplitOptions.None).Length - 1);
        }
    }
}
