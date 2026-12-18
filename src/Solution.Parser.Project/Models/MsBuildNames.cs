namespace Solution.Parser.Project
{
    /// <summary>
    /// The names MSBuild files are made of, as constants, so a rule reads
    /// <c>file.ItemsOf(MsBuildNames.Item.PackageReference)</c> instead of repeating strings
    /// (like <c>MediaTypeNames.Application.Json</c>). The members take plain strings as well, for names not listed here.
    /// </summary>
    public static class MsBuildNames
    {
        /// <summary>The files MSBuild and the tools around it pick up by name.</summary>
        public static class File
        {
            /// <summary>MSBuild imports it before the csproj, from the project folder upwards.</summary>
            public const string DirectoryBuildProps = "Directory.Build.props";

            /// <summary>MSBuild imports it after the csproj, from the project folder upwards.</summary>
            public const string DirectoryBuildTargets = "Directory.Build.targets";

            /// <summary>Central package management, from the project folder upwards.</summary>
            public const string DirectoryPackagesProps = "Directory.Packages.props";

            public const string GlobalJson = "global.json";

            public const string NuGetConfig = "nuget.config";

            public const string EditorConfig = ".editorconfig";

            /// <summary>The extension of a C# project file, with the dot.</summary>
            public const string CSharpProjectExtension = ".csproj";
        }

        /// <summary>The XML elements that give an MSBuild file its structure.</summary>
        public static class Element
        {
            public const string Project = "Project";
            public const string PropertyGroup = "PropertyGroup";
            public const string ItemGroup = "ItemGroup";
            public const string Import = "Import";
            public const string Target = "Target";
            public const string Choose = "Choose";
            public const string When = "When";
            public const string Otherwise = "Otherwise";
        }

        /// <summary>The attributes on those elements and on items: what an item is about, and when it applies.</summary>
        public static class Attribute
        {
            public const string Include = "Include";
            public const string Update = "Update";
            public const string Remove = "Remove";
            public const string Exclude = "Exclude";
            public const string Condition = "Condition";
            public const string Label = "Label";
            public const string Sdk = "Sdk";

            /// <summary>The file an <see cref="Element.Import"/> brings in.</summary>
            public const string Project = "Project";
        }

        /// <summary>The item types, the elements inside an <c>ItemGroup</c>.</summary>
        public static class Item
        {
            public const string PackageReference = "PackageReference";
            public const string PackageVersion = "PackageVersion";
            public const string ProjectReference = "ProjectReference";
            public const string Reference = "Reference";
            public const string Compile = "Compile";
            public const string Page = "Page";
            public const string Content = "Content";
            public const string None = "None";
            public const string Resource = "Resource";
            public const string EmbeddedResource = "EmbeddedResource";
            public const string ApplicationDefinition = "ApplicationDefinition";
            public const string InternalsVisibleTo = "InternalsVisibleTo";
        }

        /// <summary>The properties, the elements inside a <c>PropertyGroup</c>.</summary>
        public static class Property
        {
            public const string TargetFramework = "TargetFramework";
            public const string TargetFrameworks = "TargetFrameworks";
            public const string TargetFrameworkVersion = "TargetFrameworkVersion";
            public const string AssemblyName = "AssemblyName";
            public const string RootNamespace = "RootNamespace";
            public const string OutputType = "OutputType";
            public const string Nullable = "Nullable";
            public const string ImplicitUsings = "ImplicitUsings";
            public const string LangVersion = "LangVersion";
            public const string TreatWarningsAsErrors = "TreatWarningsAsErrors";
            public const string NoWarn = "NoWarn";
            public const string IsPackable = "IsPackable";
            public const string IsTestProject = "IsTestProject";
            public const string ManagePackageVersionsCentrally = "ManagePackageVersionsCentrally";
            public const string DocumentationFile = "DocumentationFile";
            public const string ProjectGuid = "ProjectGuid";
            public const string ProjectTypeGuids = "ProjectTypeGuids";
        }

        /// <summary>The metadata of an item, written as an attribute or as a child element.</summary>
        public static class Metadata
        {
            public const string Version = "Version";
            public const string VersionOverride = "VersionOverride";
            public const string Name = "Name";
            public const string HintPath = "HintPath";
            public const string Private = "Private";
            public const string SpecificVersion = "SpecificVersion";
            public const string CopyToOutputDirectory = "CopyToOutputDirectory";
        }
    }
}
