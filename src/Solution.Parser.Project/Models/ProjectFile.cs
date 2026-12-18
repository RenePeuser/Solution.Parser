using System;
using System.Collections.Immutable;
using System.Diagnostics;
using System.IO;
using System.IO.Enumeration;
using System.Linq;
using System.Xml.Linq;
using Argument.Check;

namespace Solution.Parser.Project
{
    [DebuggerDisplay("{AssemblyName}")]
    public class ProjectFile
    {
        internal ProjectFile(Guid guid,
                             XDocument document,
                             FileInfo fileInfo,
                             string assemblyName,
                             ImmutableList<AssemblyReference> assemblyReferences,
                             ImmutableList<ProjectReference> projectReferences,
                             ImmutableList<ProjectType> projectTypes,
                             ImmutableList<Import> imports,
                             ImmutableList<FileInfo> sourceFiles,
                             ImmutableList<ProjectContentItem> projectContentItems,
                             ImmutableList<Package> packages,
                             ImmutableList<PackageReference> packageReferences,
                             ImmutableList<string> targetFrameworkVersion,
                             ImmutableList<ProjectFile> buildDependencies,
                             string buildRoot,
                             string documentationFile)
        {
            Throw.IfNull(document);
            Throw.IfNull(fileInfo);
            Throw.IfNull(assemblyReferences);
            Throw.IfNull(projectReferences);
            Throw.IfNull(projectTypes);
            Throw.IfNull(imports);
            Throw.IfNull(sourceFiles);
            Throw.IfNull(projectContentItems);
            Throw.IfNull(packages);
            Throw.IfNull(packageReferences);

            Guid = guid;
            Document = document;
            FileInfo = fileInfo;
            AssemblyName = assemblyName;
            AssemblyReferences = assemblyReferences;
            ProjectReferences = projectReferences;
            ProjectTypes = projectTypes;
            Imports = imports;
            SourceFiles = sourceFiles;
            ContentItems = projectContentItems;
            TargetFrameworkVersion = targetFrameworkVersion;
            BuildDependencies = buildDependencies;
            BuildRoot = buildRoot;
            DocumentationFile = documentationFile;
            Packages = packages;
            PackageReferences = packageReferences;

            _msBuildFile = new Lazy<MsBuildFile>(() => MsBuildFileParser.Parse(FileInfo, Document));
            _directoryBuildProps = new Lazy<ImmutableList<MsBuildFile>>(() => MsBuildFileCache.Chain(FileInfo.Directory, MsBuildNames.File.DirectoryBuildProps));
            _directoryBuildTargets = new Lazy<ImmutableList<MsBuildFile>>(() => MsBuildFileCache.Chain(FileInfo.Directory, MsBuildNames.File.DirectoryBuildTargets));
            _directoryPackagesProps = new Lazy<MsBuildFile?>(() => MsBuildFileCache.Nearest(FileInfo.Directory, MsBuildNames.File.DirectoryPackagesProps));
            _msBuildFiles = new Lazy<ImmutableList<MsBuildFile>>(() => [.. _directoryBuildTargets.Value, MsBuildFile, .. _directoryBuildProps.Value]);
        }

        private readonly Lazy<MsBuildFile> _msBuildFile;

        private readonly Lazy<ImmutableList<MsBuildFile>> _directoryBuildProps;

        private readonly Lazy<ImmutableList<MsBuildFile>> _directoryBuildTargets;

        private readonly Lazy<MsBuildFile?> _directoryPackagesProps;

        private readonly Lazy<ImmutableList<MsBuildFile>> _msBuildFiles;

        /// <summary>Parses the csproj at <paramref name="path"/>, on its own, without its solution.</summary>
        public static ProjectFile Parse(string path)
        {
            Throw.IfNullOrWhiteSpace(path);

            return Parse(new FileInfo(path));
        }

        /// <summary>Parses the given csproj, on its own, without its solution.</summary>
        public static ProjectFile Parse(FileInfo fileInfo)
        {
            return ProjectFileParser.Parse(fileInfo);
        }

        /// <summary>
        /// The same project with its build dependencies filled in. Resolving those needs the whole
        /// solution, so the solution package asks for this copy rather than reaching for the
        /// constructor, which it can no longer see across the assembly boundary.
        /// </summary>
        public ProjectFile WithBuildDependencies(ImmutableList<ProjectFile> buildDependencies)
        {
            Throw.IfNull(buildDependencies);

            return new ProjectFile(Guid,
                                   Document,
                                   FileInfo,
                                   AssemblyName,
                                   AssemblyReferences,
                                   ProjectReferences,
                                   ProjectTypes,
                                   Imports,
                                   SourceFiles,
                                   ContentItems,
                                   Packages,
                                   PackageReferences,
                                   TargetFrameworkVersion,
                                   buildDependencies,
                                   BuildRoot,
                                   DocumentationFile);
        }

        public ImmutableList<PackageReference> PackageReferences { get; }

        public string AssemblyName { get; }

        public ImmutableList<ProjectType> ProjectTypes { get; }

        public FileInfo FileInfo { get; }

        /// <summary>The project name, the file name of the csproj without extension.</summary>
        public string Name => System.IO.Path.GetFileNameWithoutExtension(FileInfo.Name);

        /// <summary>The full path of the csproj.</summary>
        public string Path => FileInfo.FullName;

        public Guid Guid { get; }

        public XDocument Document { get; }

        public ImmutableList<AssemblyReference> AssemblyReferences { get; }

        public ImmutableList<ProjectReference> ProjectReferences { get; }

        public ImmutableList<Import> Imports { get; }

        /// <summary>
        /// Every file that belongs to the project, without deciding what kind of file it is.
        /// </summary>
        /// <remarks>
        /// The typed views live in the language packages, as <c>SourceFiles.GetCSharpFiles()</c> and
        /// <c>SourceFiles.GetXamlFiles()</c>. That is what keeps this package language agnostic: while
        /// <c>ProjectFile</c> itself carried <c>CSharpFileInfos</c> and <c>XamlFileInfos</c>, anyone
        /// reading a solution had to pull both languages whether they used them or not.
        /// </remarks>
        public ImmutableList<FileInfo> SourceFiles { get; }

        public ImmutableList<ProjectContentItem> ContentItems { get; }

        public ImmutableList<Package> Packages { get; }

        public ImmutableList<ProjectFile> BuildDependencies { get; }

        public ImmutableList<string> TargetFrameworkVersion { get; }

        public string BuildRoot { get; }

        /// <summary>The folder of the csproj.</summary>
        public DirectoryInfo Directory => FileInfo.Directory!;

        /// <summary>The csproj itself as MSBuild file: its own properties and items, with their lines.</summary>
        public MsBuildFile MsBuildFile => _msBuildFile.Value;

        /// <summary>The <c>Sdk</c> of the project element, as in <c>Microsoft.NET.Sdk.Web</c>; empty for an old style project.</summary>
        public string Sdk => MsBuildFile.Sdk;

        /// <summary>The Directory.Build.props MSBuild imports before the csproj, the nearest one from the project folder upwards.</summary>
        public MsBuildFile? DirectoryBuildProps => _directoryBuildProps.Value.FirstOrDefault();

        /// <summary>The Directory.Build.targets MSBuild imports after the csproj, the nearest one from the project folder upwards.</summary>
        public MsBuildFile? DirectoryBuildTargets => _directoryBuildTargets.Value.FirstOrDefault();

        /// <summary>The Directory.Packages.props of central package management, the nearest one from the project folder upwards.</summary>
        public MsBuildFile? DirectoryPackagesProps => _directoryPackagesProps.Value;

        /// <summary>
        /// Every file that sets properties of this project, the one that wins first: the Directory.Build.targets
        /// (evaluated after the csproj), the csproj, then the Directory.Build.props. A Directory.Build file that
        /// imports the one above (<c>GetPathOfFileAbove</c>) brings that one along, right after itself.
        /// </summary>
        public ImmutableList<MsBuildFile> MsBuildFiles => _msBuildFiles.Value;

        /// <summary>
        /// The value the project ends up with for a property, and the file that sets it: the last
        /// unconditional declaration in the file that wins (see <see cref="MsBuildFiles"/>). Conditions are
        /// not evaluated, so conditional declarations do not count. Null when no file sets it.
        /// </summary>
        public MsBuildProperty? Property([MsBuildName(MsBuildNameKind.Property)] string name)
        {
            Throw.IfNullOrWhiteSpace(name);

            return MsBuildFiles.Select(file => file.Property(name)).FirstOrDefault(property => property is not null);
        }

        /// <summary>True when the project ends up with <c>true</c> for the property, as in <c>project.IsTrue("IsPackable")</c>.</summary>
        public bool IsTrue([MsBuildName(MsBuildNameKind.Property)] string name)
        {
            return Property(name)?.IsTrue ?? false;
        }

        /// <summary>
        /// Every unconditional declaration of the property across <see cref="MsBuildFiles"/>, the winning one
        /// first. Two with the same value mean one of them is redundant.
        /// </summary>
        public ImmutableList<MsBuildProperty> DeclarationsOf(string name)
        {
            Throw.IfNullOrWhiteSpace(name);

            return MsBuildFiles.Select(file => file.Property(name)).OfType<MsBuildProperty>().ToImmutableList();
        }

        /// <summary>
        /// The version the project gets for a package: a <c>VersionOverride</c> or <c>Version</c> in the csproj
        /// or a Directory.Build file, else the <c>PackageVersion</c> of the Directory.Packages.props. Null when
        /// none of them names it.
        /// </summary>
        public string? PackageVersionOf(string packageId)
        {
            Throw.IfNullOrWhiteSpace(packageId);

            var references = MsBuildFiles.SelectMany(file => file.PackageReferences)
                                         .Where(reference => reference.Identity.Equals(packageId, StringComparison.OrdinalIgnoreCase))
                                         .ToList();

            return references.Select(reference => reference.VersionOverride).FirstOrDefault(version => version is not null)
                   ?? references.Select(reference => reference.Version).FirstOrDefault(version => version is not null)
                   ?? DirectoryPackagesProps?.PackageVersions.LastOrDefault(version => version.Identity.Equals(packageId, StringComparison.OrdinalIgnoreCase))?.Version;
        }

        /// <summary>
        /// The files of the project whose name matches <paramref name="searchPattern"/>, with <c>*</c> and <c>?</c>
        /// as in <c>Directory.EnumerateFiles</c>: <c>Files("appsettings*.json")</c>, <c>Files("Dockerfile")</c>.
        /// Build output is never part of it.
        /// </summary>
        public ImmutableList<FileInfo> Files(string searchPattern)
        {
            Throw.IfNullOrWhiteSpace(searchPattern);

            return SourceFiles.Where(file => FileSystemName.MatchesSimpleExpression(searchPattern, file.Name)).ToImmutableList();
        }

        public string DocumentationFile { get; }
    }
}
