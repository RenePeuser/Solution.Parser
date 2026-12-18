using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Solution.Parser.Project;

namespace Solution.Parser.Sln.Test
{
    /// <summary>The constants are the names MSBuild uses, and the parsers find what they name.</summary>
    [TestClass]
    public class MsBuildNamesTest
    {
        [TestMethod]
        public void Every_Name_Is_Spelled_Like_Its_Constant()
        {
            var groups = new[] { typeof(MsBuildNames.Element), typeof(MsBuildNames.Attribute), typeof(MsBuildNames.Item),
                                 typeof(MsBuildNames.Property), typeof(MsBuildNames.Metadata) };

            var wrong = groups.SelectMany(group => group.GetFields(BindingFlags.Public | BindingFlags.Static))
                              .Where(field => (string?)field.GetRawConstantValue() != field.Name)
                              .Select(field => $"{field.DeclaringType!.Name}.{field.Name}")
                              .ToList();

            CollectionAssert.AreEqual(Array.Empty<string>(), wrong);
        }

        [TestMethod]
        public void The_Parser_Finds_What_The_Constants_Name()
        {
            var root = Directory.CreateTempSubdirectory("Solution.Parser.Names.");
            try
            {
                var path = Path.Combine(root.FullName, MsBuildNames.File.DirectoryPackagesProps);
                File.WriteAllText(path, "<Project><PropertyGroup><ManagePackageVersionsCentrally>true</ManagePackageVersionsCentrally></PropertyGroup>"
                                        + "<ItemGroup><PackageVersion Include=\"Serilog\" Version=\"4.0.0\" /></ItemGroup></Project>");

                var file = MsBuildFile.Find(MsBuildNames.File.DirectoryPackagesProps, root)!;

                Assert.IsTrue(file.Property(MsBuildNames.Property.ManagePackageVersionsCentrally)!.IsTrue);
                Assert.AreEqual("4.0.0", file.ItemsOf(MsBuildNames.Item.PackageVersion).Single().MetadataOf(MsBuildNames.Metadata.Version));
            }
            finally
            {
                root.Delete(recursive: true);
            }
        }
    }
}
