using System;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using Argument.Check;

namespace Solution.Parser.Project
{
    /// <summary>
    /// What the MSBuild records can be asked: they only hold what the file says, the questions live here
    /// and read the same, as in <c>file.Property("Nullable")</c> or <c>MsBuildFile.Find(...)</c>.
    /// </summary>
    public static class MsBuildExtensions
    {
        extension(MsBuildFile)
        {
            /// <summary>MSBuild imports it before the csproj, from the project folder upwards.</summary>
            public static string DirectoryBuildProps => "Directory.Build.props";

            /// <summary>MSBuild imports it after the csproj, from the project folder upwards.</summary>
            public static string DirectoryBuildTargets => "Directory.Build.targets";

            /// <summary>Central package management, from the project folder upwards.</summary>
            public static string DirectoryPackagesProps => "Directory.Packages.props";

            /// <summary>Parses the MSBuild file at <paramref name="path"/>.</summary>
            public static MsBuildFile Parse(string path)
            {
                Throw.IfNullOrWhiteSpace(path);

                return MsBuildFileCache.Load(new FileInfo(path));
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
            /// <param name="fileName">As in <c>MsBuildFile.DirectoryBuildProps</c>.</param>
            /// <param name="startDirectory">The project folder, or the solution folder.</param>
            public static MsBuildFile? Find(string fileName,
                                            DirectoryInfo startDirectory)
            {
                Throw.IfNullOrWhiteSpace(fileName);
                Throw.IfNull(startDirectory);

                return MsBuildFileCache.Nearest(startDirectory, fileName);
            }
        }

        extension(MsBuildFile file)
        {
            /// <summary>The file name, as in <c>Directory.Build.props</c>.</summary>
            public string Name => file.FileInfo.Name;

            public string Path => file.FileInfo.FullName;

            public ImmutableList<MsBuildItem> PackageReferences => file.ItemsOf("PackageReference");

            /// <summary>The <c>PackageVersion</c> items, what a Directory.Packages.props declares.</summary>
            public ImmutableList<MsBuildItem> PackageVersions => file.ItemsOf("PackageVersion");

            /// <summary>The <c>ProjectReference</c> items; the <see cref="MsBuildItem"/> identity is the referenced project path as written.</summary>
            public ImmutableList<MsBuildItem> ProjectReferences => file.ItemsOf("ProjectReference");

            /// <summary>The items of one type, as in <c>ItemsOf("InternalsVisibleTo")</c>.</summary>
            public ImmutableList<MsBuildItem> ItemsOf(string type)
            {
                Throw.IfNullOrWhiteSpace(type);

                return file.Items.Where(item => item.Type.Equals(type, StringComparison.OrdinalIgnoreCase)).ToImmutableList();
            }

            /// <summary>
            /// The value this file sets for the property without any condition: the last unconditional
            /// declaration, as MSBuild lets the last one win. Null when the file does not set it unconditionally.
            /// </summary>
            public MsBuildProperty? Property(string name)
            {
                Throw.IfNullOrWhiteSpace(name);

                return file.Properties.LastOrDefault(property => !property.IsConditional && property.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
            }

            /// <summary>
            /// True when the file imports the next file of its own name further up, the usual
            /// <c>$([MSBuild]::GetPathOfFileAbove('Directory.Build.props', ...))</c> chain. MSBuild stops at the
            /// nearest Directory.Build file otherwise.
            /// </summary>
            public bool ImportsTheOneAbove => file.Imports.Any(import => import.Project.Contains("FileAbove", StringComparison.OrdinalIgnoreCase)
                                                                         && import.Project.Contains(file.Name, StringComparison.OrdinalIgnoreCase));

            /// <summary>
            /// The files this one imports that can be found without evaluating MSBuild (see
            /// <see cref="Import.ResolvedFile"/>), read like any other MSBuild file.
            /// </summary>
            public ImmutableList<MsBuildFile> ImportedFiles => file.Imports.Select(import => import.ResolvedFile)
                                                                   .OfType<FileInfo>()
                                                                   .Select(imported => MsBuildFileCache.Load(imported))
                                                                   .ToImmutableList();
        }

        extension(MsBuildProperty property)
        {
            /// <summary>True when a condition decides whether the declaration applies.</summary>
            public bool IsConditional => property.Condition.Length > 0;

            /// <summary>True when the value is <c>true</c>, in any casing, the way MSBuild compares booleans.</summary>
            public bool IsTrue => property.Value.Equals("true", StringComparison.OrdinalIgnoreCase);

            /// <summary>
            /// The value as a list, for the properties that hold several separated by <c>;</c>
            /// (<c>TargetFrameworks</c>, <c>NoWarn</c>, <c>DefineConstants</c>): trimmed, without empty entries.
            /// </summary>
            public ImmutableList<string> Values => property.Value.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToImmutableList();
        }

        extension(MsBuildItem item)
        {
            /// <summary>What the item is about: its <c>Include</c>, else its <c>Update</c>, else its <c>Remove</c>.</summary>
            public string Identity => item.Include ?? item.Update ?? item.Remove ?? string.Empty;

            public bool IsConditional => item.Condition.Length > 0;

            /// <summary>The <c>Version</c> metadata, the one most rules ask for.</summary>
            public string? Version => item.MetadataOf("Version");

            /// <summary>The <c>VersionOverride</c> metadata of a <c>PackageReference</c> under central package management.</summary>
            public string? VersionOverride => item.MetadataOf("VersionOverride");

            /// <summary>The value of one metadata, null when the item does not set it.</summary>
            public string? MetadataOf(string name)
            {
                return item.Metadata.TryGetValue(name, out var value) ? value : null;
            }
        }
    }
}
