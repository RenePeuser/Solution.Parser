using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using AspNetCore.Simple.MsTest.Sdk;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Solution.Parser.Sln;

namespace Solution.Parser.Architecture.Test
{
    /// <summary>
    /// The skill that ships in the package, checked against the API it describes.
    /// </summary>
    /// <remarks>
    /// The skill is the one thing in the package that nobody compiles. Rename a property and every rule
    /// breaks at build time, except the ones the skill teaches an agent. This test reads the code of the
    /// skill and fails for every member name that no public type of the package has any more.
    /// </remarks>
    [TestClass]
    public partial class SkillTest
    {
        private static readonly string[] PackageAssemblies =
        {
            "Solution.Parser.Core", "Solution.Parser.CSharp", "Solution.Parser.CSharp.Semantic",
            "Solution.Parser.Xaml", "Solution.Parser.Nuspec", "Solution.Parser.Project",
            "Solution.Parser.Sln", "Solution.Parser.AspNet",
        };

        /// <summary>Names of the framework and of the files the skill talks about, which no type of the package declares.</summary>
        private static readonly HashSet<string> OutsideThePackage = new(StringComparer.Ordinal)
                                                                    {
                                                                        // System and LINQ
                                                                        "Any",
                                                                        "All",
                                                                        "Select",
                                                                        "Where",
                                                                        "First",
                                                                        "FirstOrDefault",
                                                                        "LastOrDefault",
                                                                        "ToHashSet",
                                                                        "ToList",
                                                                        "Order",
                                                                        "Sleep",
                                                                        "Now",
                                                                        "UtcNow",
                                                                        "Today",
                                                                        "Json",
                                                                        "Contains",
                                                                        "StartsWith",
                                                                        "EndsWith",
                                                                        "Replace",
                                                                        "Length",
                                                                        "Name",
                                                                        "Count",
                                                                        "Equals",
                                                                        "ToString",
                                                                        "Ordinal",
                                                                        "Id",
                                                                        "Value",
                                                                        "Message",
                                                                        "IsNullOrWhiteSpace",
                                                                        "AreEqual",

                                                                        // variables of the samples, written as the first item of a list of members
                                                                        "method",
                                                                        "parameter",
                                                                        "project",

                                                                        // files and folders
                                                                        "Build",
                                                                        "props",
                                                                        "targets",
                                                                        "sln",
                                                                        "slnx",
                                                                        "csproj",
                                                                        "md",
                                                                        "json",
                                                                        "config",
                                                                        "xaml",
                                                                        "cs",
                                                                        "Parser",
                                                                        "assets",

                                                                        // the user's own code in the samples
                                                                        "MySolution",
                                                                        "Sample",
                                                                        "Person",
                                                                        "Order",
                                                                        "Rule",
                                                                        "Foo",
                                                                        "Money",
                                                                        "Status",
                                                                        "Kind",
                                                                        "Operator",
                                                                    };

        [GeneratedRegex(@"```(?<lang>\w*)\r?\n(?<code>.*?)```", RegexOptions.Singleline)]
        private static partial Regex FencedBlock();

        [GeneratedRegex(@"(?<!`)`(?<code>[^`\r\n]+)`(?!`)")]
        private static partial Regex InlineCode();

        [GeneratedRegex(@"\$""(?<text>(?:[^""\\]|\\.)*)""")]
        private static partial Regex InterpolatedString();

        [GeneratedRegex(@"""(?:[^""\\]|\\.)*""")]
        private static partial Regex PlainString();

        [GeneratedRegex(@"\{(?<expression>[^{}]+)\}")]
        private static partial Regex Hole();

        [GeneratedRegex(@"(?:\.|(?<=\s/\s))(?<name>[A-Za-z_]\w*)")]
        private static partial Regex MemberName();

        [GeneratedRegex(@"^name:\s*(?<name>\S+)", RegexOptions.Multiline)]
        private static partial Regex SkillName();

        [GeneratedRegex(@"\]\((?<target>[^)#]+)(#[^)]*)?\)")]
        private static partial Regex MarkdownLink();

        private static DirectoryInfo _skill = null!;

        private static HashSet<string> _apiNames = null!;

        [ClassInitialize]
        public static void ClassInit(TestContext _)
        {
            var solution = SolutionFile.Find("Solution.Parser.sln");

            _skill = new DirectoryInfo(Path.Combine(solution.Directory.FullName, ".claude", "skills",
                                                    "solution-parser"));

            _apiNames = PackageAssemblies.SelectMany(PublicNamesOf).ToHashSet(StringComparer.Ordinal);
        }

        [TestMethod]
        public void The_Skill_Folder_Is_Named_Like_Its_Skill()
        {
            var name = SkillName().Match(File.ReadAllText(Path.Combine(_skill.FullName, "SKILL.md"))).Groups["name"].Value;

            Assert.That.AreEqual(_skill.Name, name,
                                 because: "Claude Code lists the skill by its name and the package copies the folder, so both have to say the same",
                                 fix: "Rename the folder or the name in the front matter of SKILL.md");
        }

        [TestMethod]
        public void The_Skill_Links_Only_To_Files_Of_Its_Own_Folder()
        {
            var broken = from file in SkillFiles()
                         from link in MarkdownLink().Matches(File.ReadAllText(file)).Select(m => m.Groups["target"].Value)
                         where !link.StartsWith("http", StringComparison.Ordinal)
                         where !File.Exists(Path.Combine(_skill.FullName, link))
                         select $"{Path.GetFileName(file)} links to {link}";

            Assert.That.HasCount(0,
                                 broken.ToList(),
                                 because: "the consumer only has the skill folder, not this repository",
                                 fix: "Point the link at a file in the skill folder, or drop it");
        }

        [TestMethod]
        public void Every_Name_The_Skill_Uses_Exists_In_The_Package()
        {
            var unknown = (from file in SkillFiles()
                           from name in MemberNamesIn(File.ReadAllText(file))
                           where !_apiNames.Contains(name) && !OutsideThePackage.Contains(name)
                           select $"{Path.GetFileName(file)}: {name}")
                          .Distinct()
                          .Order(StringComparer.Ordinal)
                          .ToList();

            Assert.That.HasCount(0,
                                 unknown,
                                 because: "an agent copies what the skill shows, and a renamed or invented member only fails in the consumer's build:" + Environment.NewLine + string.Join(Environment.NewLine, unknown),
                                 fix: "Correct the name in the skill. If it is a name of the framework or of the user's own code, add it to OutsideThePackage");
        }

        private static IEnumerable<string> SkillFiles()
        {
            return _skill.EnumerateFiles("*.md", SearchOption.AllDirectories).Select(f => f.FullName);
        }

        private static IEnumerable<string> PublicNamesOf(string assemblyName)
        {
            const BindingFlags all = BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static;

            foreach (var type in Assembly.Load(assemblyName).GetExportedTypes())
            {
                yield return type.Name.Split('`')[0];

                foreach (var segment in (type.Namespace ?? string.Empty).Split('.'))
                {
                    yield return segment;
                }

                foreach (var member in type.GetMembers(all))
                {
                    yield return member.Name;
                }
            }
        }

        private static IEnumerable<string> MemberNamesIn(string markdown)
        {
            var fenced = FencedBlock().Matches(markdown).Where(m => m.Groups["lang"].Value is not ("sh" or "xml"));

            var code = fenced.Select(m => m.Groups["code"].Value)
                             .Concat(InlineCode().Matches(FencedBlock().Replace(markdown, string.Empty)).Select(m => m.Groups["code"].Value));

            foreach (var block in code)
            {
                foreach (var line in block.Split('\n'))
                {
                    foreach (Match match in MemberName().Matches(WithoutCommentsAndStrings(line)))
                    {
                        yield return match.Groups["name"].Value;
                    }
                }
            }
        }

        private static string WithoutCommentsAndStrings(string line)
        {
            var comment = line.IndexOf("//", StringComparison.Ordinal);
            var code = comment >= 0 ? line[..comment] : line;

            // What is written inside the holes of an interpolated string is code, the text around it is not.
            code = InterpolatedString().Replace(code, m => string.Join(' ', Hole().Matches(m.Groups["text"].Value).Select(h => h.Groups["expression"].Value)));

            return PlainString().Replace(code, string.Empty);
        }
    }
}
