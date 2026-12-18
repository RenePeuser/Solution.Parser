using System;
using System.Collections.Immutable;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using Argument.Check;

namespace Solution.Parser.Project
{
    /// <summary>
    /// An MSBuild file read as written: a csproj, a Directory.Build.props or .targets, a Directory.Packages.props
    /// or any imported props file. Nothing is evaluated: properties keep their <c>$(...)</c>, conditions are
    /// reported, not decided. What one project ends up with is <see cref="ProjectFile.Property"/>.
    /// </summary>
    [DebuggerDisplay("{Path}")]
    public sealed class MsBuildFile
    {
        /// <summary>MSBuild imports it before the csproj, from the project folder upwards.</summary>
        public const string DirectoryBuildProps = "Directory.Build.props";

        /// <summary>MSBuild imports it after the csproj, from the project folder upwards.</summary>
        public const string DirectoryBuildTargets = "Directory.Build.targets";

        /// <summary>Central package management, from the project folder upwards.</summary>
        public const string DirectoryPackagesProps = "Directory.Packages.props";

        internal MsBuildFile(FileInfo fileInfo,
                             XDocument document)
        {
            FileInfo = fileInfo;
            Document = document;

            var root = document.Root;

            var elements = root is null
                               ? ImmutableList<XElement>.Empty
                               : root.Descendants().Where(element => !IsInTarget(element)).ToImmutableList();

            Properties = elements.Where(element => element.Parent?.Name.LocalName == "PropertyGroup")
                                 .Select(element => new MsBuildProperty(element, this))
                                 .ToImmutableList();

            Items = elements.Where(element => element.Parent?.Name.LocalName == "ItemGroup")
                            .Select(element => new MsBuildItem(element, this))
                            .ToImmutableList();

            Imports = elements.Where(element => element.Name.LocalName == "Import")
                              .Select(element => new Import(element.Attribute("Project")?.Value ?? string.Empty))
                              .ToImmutableList();
        }

        /// <summary>Parses the MSBuild file at <paramref name="path"/>.</summary>
        public static MsBuildFile Parse(string path)
        {
            Throw.IfNullOrWhiteSpace(path);

            return Parse(new FileInfo(path));
        }

        /// <summary>Parses the given MSBuild file. A file read before and not changed since is not read again.</summary>
        public static MsBuildFile Parse(FileInfo fileInfo)
        {
            Throw.IfNull(fileInfo);

            return MsBuildFileCache.Load(fileInfo);
        }

        /// <summary>
        /// The file MSBuild would pick up for a project in <paramref name="startDirectory"/>: the nearest
        /// <paramref name="fileName"/> in that folder or above, null when there is none.
        /// </summary>
        /// <param name="fileName">As in <see cref="DirectoryBuildProps"/>.</param>
        /// <param name="startDirectory">The project folder, or the solution folder.</param>
        public static MsBuildFile? Find(string fileName,
                                        DirectoryInfo startDirectory)
        {
            Throw.IfNullOrWhiteSpace(fileName);
            Throw.IfNull(startDirectory);

            return MsBuildFileCache.Nearest(startDirectory, fileName);
        }

        public FileInfo FileInfo { get; }

        /// <summary>The file name, as in <c>Directory.Build.props</c>.</summary>
        public string Name => FileInfo.Name;

        public string Path => FileInfo.FullName;

        /// <summary>Loaded with line info, so every element knows where it sits.</summary>
        public XDocument Document { get; }

        /// <summary>The <c>Sdk</c> of the project element, as in <c>Microsoft.NET.Sdk.Web</c>; empty when there is none.</summary>
        public string Sdk => Document.Root?.Attribute("Sdk")?.Value ?? string.Empty;

        /// <summary>
        /// Every property declaration in document order, conditional ones included. Properties set inside a
        /// <c>Target</c> are not part of the evaluation and left out.
        /// </summary>
        public ImmutableList<MsBuildProperty> Properties { get; }

        /// <summary>Every item in document order, conditional ones included, items inside a <c>Target</c> left out.</summary>
        public ImmutableList<MsBuildItem> Items { get; }

        public ImmutableList<Import> Imports { get; }

        public ImmutableList<MsBuildItem> PackageReferences => ItemsOf("PackageReference");

        /// <summary>The <c>PackageVersion</c> items, what a Directory.Packages.props declares.</summary>
        public ImmutableList<MsBuildItem> PackageVersions => ItemsOf("PackageVersion");

        /// <summary>The items of one type, as in <c>ItemsOf("InternalsVisibleTo")</c>.</summary>
        public ImmutableList<MsBuildItem> ItemsOf(string type)
        {
            Throw.IfNullOrWhiteSpace(type);

            return Items.Where(item => item.Type.Equals(type, StringComparison.OrdinalIgnoreCase)).ToImmutableList();
        }

        /// <summary>
        /// The value this file sets for the property without any condition: the last unconditional
        /// declaration, as MSBuild lets the last one win. Null when the file does not set it unconditionally.
        /// </summary>
        public MsBuildProperty? Property(string name)
        {
            Throw.IfNullOrWhiteSpace(name);

            return Properties.LastOrDefault(property => !property.IsConditional && property.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>
        /// True when the file imports the next file of its own name further up, the usual
        /// <c>$([MSBuild]::GetPathOfFileAbove('Directory.Build.props', ...))</c> chain. MSBuild stops at the
        /// nearest Directory.Build file otherwise.
        /// </summary>
        public bool ImportsTheOneAbove => Imports.Any(import => import.Project.Contains("FileAbove", StringComparison.OrdinalIgnoreCase)
                                                                && import.Project.Contains(Name, StringComparison.OrdinalIgnoreCase));

        private static bool IsInTarget(XElement element)
        {
            return element.Ancestors().Any(ancestor => ancestor.Name.LocalName == "Target");
        }
    }

    internal static class MsBuildConditions
    {
        /// <summary>The conditions an element depends on, its own and those of every ancestor, joined with 'and'.</summary>
        internal static string Of(XElement element)
        {
            var conditions = element.AncestorsAndSelf()
                                    .TakeWhile(ancestor => ancestor.Parent is not null)

                                    // An Otherwise has no condition of its own, it applies when no When does
                                    .Select(ancestor => ancestor.Name.LocalName == "Otherwise" ? "otherwise" : ancestor.Attribute("Condition")?.Value.Trim())
                                    .Where(condition => !string.IsNullOrEmpty(condition))
                                    .Reverse()
                                    .ToList();

            return conditions.Count switch
            {
                0 => string.Empty,
                1 => conditions[0]!,
                _ => string.Join(" and ", conditions.Select(condition => $"({condition})"))
            };
        }
    }
}
