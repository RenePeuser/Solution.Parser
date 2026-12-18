using System;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Solution.Parser.Project;

namespace Solution.Parser.Sln.Test
{
    /// <summary>
    /// The Directory.Build files and the other repository files every solution has, read out of the box. Each
    /// test builds its own small repository in a temp folder, so precedence and nesting are exactly what the
    /// test says.
    /// </summary>
    [TestClass]
    public class MsBuildFilesTest
    {
        private DirectoryInfo _root = null!;

        [TestInitialize]
        public void Init()
        {
            _root = Directory.CreateTempSubdirectory("Solution.Parser.MsBuild.");
        }

        [TestCleanup]
        public void Cleanup()
        {
            _root.Delete(recursive: true);
        }

        private FileInfo Write(string relativePath,
                               string content)
        {
            var file = new FileInfo(Path.Combine(_root.FullName, relativePath));
            file.Directory!.Create();
            File.WriteAllText(file.FullName, content);

            return file;
        }

        private ProjectFile Csproj(string relativePath,
                                   string body = "")
        {
            return ProjectFile.Parse(Write(relativePath, $"<Project Sdk=\"Microsoft.NET.Sdk\">{body}</Project>"));
        }

        private const string PropsSetsNullable = "<Project><PropertyGroup><Nullable>enable</Nullable></PropertyGroup></Project>";

        [TestMethod]
        public void The_Directory_Build_Targets_Wins_Over_The_Csproj_And_The_Csproj_Over_The_Props()
        {
            Write(MsBuildNames.File.DirectoryBuildProps, "<Project><PropertyGroup><Mode>props</Mode></PropertyGroup></Project>");
            Write(MsBuildNames.File.DirectoryBuildTargets, "<Project><PropertyGroup><Mode>targets</Mode></PropertyGroup></Project>");
            var project = Csproj("src/A/A.csproj", "<PropertyGroup><Mode>csproj</Mode></PropertyGroup>");

            Assert.AreEqual("targets", project.Property("Mode")!.Value);
            Assert.AreEqual(MsBuildNames.File.DirectoryBuildTargets, project.Property("Mode")!.DeclaredIn.Name);
            Assert.AreEqual("targets, csproj, props", string.Join(", ", project.DeclarationsOf("Mode").Select(p => p.Value)));
        }

        [TestMethod]
        public void A_Setting_Only_The_Props_Declares_Comes_From_The_Props()
        {
            Write(MsBuildNames.File.DirectoryBuildProps, PropsSetsNullable);
            var project = Csproj("src/A/A.csproj");

            Assert.AreEqual("enable", project.Property(MsBuildNames.Property.Nullable)!.Value);
            Assert.AreEqual(Path.Combine(_root.FullName, MsBuildNames.File.DirectoryBuildProps), project.DirectoryBuildProps!.Path);
            Assert.IsNull(project.DirectoryBuildTargets);
            Assert.IsNull(project.Property(MsBuildNames.Property.LangVersion));
        }

        [TestMethod]
        public void Conditional_Declarations_Are_Reported_But_Do_Not_Decide_The_Value()
        {
            Write(MsBuildNames.File.DirectoryBuildProps, PropsSetsNullable);

            var project = Csproj("A/A.csproj",
                                 "<PropertyGroup Condition=\"'$(Configuration)' == 'Debug'\"><Nullable>disable</Nullable></PropertyGroup>"
                                 + "<Choose><When Condition=\"true\"><PropertyGroup><Nullable>annotations</Nullable></PropertyGroup></When>"
                                 + "<Otherwise><PropertyGroup><Nullable>warnings</Nullable></PropertyGroup></Otherwise></Choose>");

            Assert.AreEqual("enable", project.Property(MsBuildNames.Property.Nullable)!.Value);

            var declarations = project.MsBuildFile.Properties;
            Assert.HasCount(3, declarations);
            Assert.IsTrue(declarations.All(p => p.IsConditional));
            Assert.AreEqual("'$(Configuration)' == 'Debug'", declarations[0].Condition);
        }

        [TestMethod]
        public void Properties_Set_Inside_A_Target_Are_No_Declarations()
        {
            var project = Csproj("A/A.csproj", "<Target Name=\"X\"><PropertyGroup><Nullable>disable</Nullable></PropertyGroup></Target>");

            Assert.IsEmpty(project.MsBuildFile.Properties);
            Assert.IsNull(project.Property(MsBuildNames.Property.Nullable));
        }

        [TestMethod]
        public void A_Nearer_Props_Hides_The_Root_One_Unless_It_Imports_It()
        {
            Write(MsBuildNames.File.DirectoryBuildProps, "<Project><PropertyGroup><Nullable>enable</Nullable><Root>yes</Root></PropertyGroup></Project>");
            Write("tests/Directory.Build.props", "<Project><PropertyGroup><Nullable>disable</Nullable></PropertyGroup></Project>");

            Write("samples/Directory.Build.props",
                  "<Project><Import Project=\"$([MSBuild]::GetPathOfFileAbove('Directory.Build.props', '$(MSBuildThisFileDirectory)../'))\" />"
                  + "<PropertyGroup><Nullable>warnings</Nullable></PropertyGroup></Project>");

            var test = Csproj("tests/T/T.csproj");
            var sample = Csproj("samples/S/S.csproj");

            Assert.AreEqual("disable", test.Property(MsBuildNames.Property.Nullable)!.Value);
            Assert.IsNull(test.Property("Root"), "MSBuild stops at the nearest Directory.Build.props");

            Assert.AreEqual("warnings", sample.Property(MsBuildNames.Property.Nullable)!.Value);
            Assert.AreEqual("yes", sample.Property("Root")!.Value, "the imported root props applies too");
            Assert.IsTrue(sample.DirectoryBuildProps!.ImportsTheOneAbove);
            Assert.HasCount(3, sample.MsBuildFiles);
        }

        [TestMethod]
        public void The_Package_Version_Comes_From_Central_Package_Management_Unless_Overridden()
        {
            Write(MsBuildNames.File.DirectoryPackagesProps,
                  "<Project><ItemGroup><PackageVersion Include=\"Serilog\" Version=\"4.0.0\" /><PackageVersion Include=\"Polly\"><Version>8.0.0</Version></PackageVersion></ItemGroup></Project>");

            var project = Csproj("A/A.csproj",
                                 "<ItemGroup><PackageReference Include=\"Serilog\" /><PackageReference Include=\"Polly\" VersionOverride=\"7.2.4\" /></ItemGroup>");

            Assert.AreEqual("4.0.0", project.PackageVersionOf("serilog"));
            Assert.AreEqual("7.2.4", project.PackageVersionOf("Polly"));
            Assert.IsNull(project.PackageVersionOf("Unknown"));
            Assert.AreEqual("8.0.0", project.DirectoryPackagesProps!.PackageVersions[1].Version, "metadata as child element");
        }

        [TestMethod]
        public void Properties_And_Items_Know_Their_Line()
        {
            var props = Write(MsBuildNames.File.DirectoryBuildProps, "<Project>\n  <PropertyGroup>\n    <Nullable>enable</Nullable>\n  </PropertyGroup>\n</Project>");
            var project = Csproj("A/A.csproj");

            var nullable = project.Property(MsBuildNames.Property.Nullable)!;

            Assert.AreEqual($"{props.FullName}(3,6)", nullable.Location.ToString());
            Assert.AreEqual("Nullable=enable", $"{nullable.Name}={nullable.Value}");
        }

        [TestMethod]
        public void A_Property_With_Several_Values_Reads_As_A_List()
        {
            var project = Csproj("A/A.csproj", "<PropertyGroup><TargetFrameworks> net8.0;net10.0 ;; </TargetFrameworks></PropertyGroup>");

            Assert.AreEqual("net8.0, net10.0", string.Join(", ", project.Property(MsBuildNames.Property.TargetFrameworks)!.Values));
        }

        [TestMethod]
        public void Items_Are_Found_By_Type_In_Any_Casing_And_Project_References_Have_Their_Own_View()
        {
            var project = Csproj("A/A.csproj",
                                 "<ItemGroup><ProjectReference Include=\"..\\B\\B.csproj\" /><None Include=\"x.txt\" /></ItemGroup>"
                                 + "<ItemGroup><PackageReference Include=\"Polly\" VersionOverride=\"7.2.4\" /></ItemGroup>");

            var file = project.MsBuildFile;

            Assert.AreEqual("..\\B\\B.csproj", file.ProjectReferences.Single().Identity);
            Assert.HasCount(1, file.ItemsOf("none"));
            Assert.IsEmpty(file.ItemsOf(MsBuildNames.Item.Compile));
            Assert.AreEqual("7.2.4", file.PackageReferences.Single().VersionOverride);
        }

        [TestMethod]
        public void An_Import_Of_A_File_Beside_It_Is_Resolved_And_Read()
        {
            Write("build/common.props", "<Project><PropertyGroup><Shared>yes</Shared></PropertyGroup></Project>");

            var props = Write("build/Directory.Build.props",
                              "<Project><Import Project=\"common.props\" Condition=\"Exists('common.props')\" />"
                              + "<Import Project=\"$(MSBuildThisFileDirectory)common.props\" />"
                              + "<Import Project=\"$([MSBuild]::GetPathOfFileAbove('x'))\" />"
                              + "<Import Project=\"missing.props\" />"
                              + "<Import Project=\"Sdk.props\" Sdk=\"Microsoft.NET.Sdk\" /></Project>");

            var file = MsBuildFile.Parse(props);

            Assert.HasCount(5, file.Imports);
            Assert.AreEqual("Exists('common.props')", file.Imports[0].Condition);
            Assert.AreEqual("common.props", file.Imports[0].ResolvedFile!.Name);
            Assert.AreEqual("common.props", file.Imports[1].ResolvedFile!.Name);
            Assert.IsNull(file.Imports[2].ResolvedFile, "needs evaluation");
            Assert.IsNull(file.Imports[3].ResolvedFile, "does not exist");
            Assert.AreEqual("Microsoft.NET.Sdk", file.Imports[4].Sdk);

            Assert.HasCount(2, file.ImportedFiles);
            Assert.AreEqual("yes", file.ImportedFiles[0].Property("Shared")!.Value);
        }

        [TestMethod]
        public void Files_Finds_Project_Files_By_Name_Pattern_Without_Build_Output()
        {
            Write("A/appsettings.json", "{}");
            Write("A/appsettings.Production.json", "{}");
            Write("A/bin/Debug/appsettings.json", "{}");
            Write("A/Dockerfile", "FROM x");
            var project = Csproj("A/A.csproj");

            Assert.AreEqual("appsettings.Production.json, appsettings.json",
                            string.Join(", ", project.Files("appsettings*.json").Select(f => f.Name).Order(StringComparer.Ordinal)));

            Assert.HasCount(1, project.Files("Dockerfile"));
        }

        [TestMethod]
        public void A_Changed_File_Is_Read_Again()
        {
            var props = Write(MsBuildNames.File.DirectoryBuildProps, PropsSetsNullable);
            Assert.AreEqual("enable", Csproj("A/A.csproj").Property(MsBuildNames.Property.Nullable)!.Value);

            File.WriteAllText(props.FullName, "<Project><PropertyGroup><Nullable>disable</Nullable><X>1</X></PropertyGroup></Project>");
            File.SetLastWriteTimeUtc(props.FullName, DateTime.UtcNow.AddMinutes(1));

            Assert.AreEqual("disable", Csproj("A/A.csproj").Property(MsBuildNames.Property.Nullable)!.Value);
        }

        [TestMethod]
        public void The_Solution_Knows_Its_Repository_Files()
        {
            Write(MsBuildNames.File.DirectoryBuildProps, PropsSetsNullable);
            Write(MsBuildNames.File.DirectoryBuildTargets, "<Project />");
            Write(MsBuildNames.File.DirectoryPackagesProps, "<Project />");
            Write("global.json", "{}");
            Write(".editorconfig", "root = true");
            Write("NuGet.Config", "<configuration />");
            Write("tests/Directory.Build.props", "<Project />");
            Csproj("src/A/A.csproj");
            Csproj("tests/T/T.csproj");
            var slnx = Write("Repo.slnx", "<Solution><Project Path=\"src/A/A.csproj\" /><Project Path=\"tests/T/T.csproj\" /></Solution>");

            var solution = SolutionFile.Parse(slnx);

            Assert.AreEqual(_root.FullName.TrimEnd(Path.DirectorySeparatorChar), solution.Directory.FullName.TrimEnd(Path.DirectorySeparatorChar));
            Assert.AreEqual("enable", solution.DirectoryBuildProps!.Property(MsBuildNames.Property.Nullable)!.Value);
            Assert.IsNotNull(solution.DirectoryBuildTargets);
            Assert.IsNotNull(solution.DirectoryPackagesProps);
            Assert.AreEqual("global.json", solution.GlobalJson!.Name);
            Assert.AreEqual(".editorconfig", solution.EditorConfig!.Name);
            Assert.IsNotNull(solution.NuGetConfig);
            Assert.HasCount(4, solution.DirectoryBuildFiles, "root props, targets, packages props and the tests props, each once");
        }
    }
}
