using System.Collections.Immutable;
using System.Diagnostics;
using System.Xml.Linq;

namespace Solution.Parser.Project
{
    /// <summary>
    /// One item in an <c>ItemGroup</c> of an MSBuild file, as written: a <c>PackageReference</c>,
    /// <c>PackageVersion</c>, <c>None</c>, <c>InternalsVisibleTo</c>, ... Conditions are not evaluated.
    /// </summary>
    [DebuggerDisplay("{Type} {Identity} ({DeclaredIn.Name})")]
    public sealed class MsBuildItem
    {
        internal MsBuildItem(XElement element,
                             MsBuildFile declaredIn,
                             string type,
                             string? include,
                             string? update,
                             string? remove,
                             ImmutableDictionary<string, string> metadata,
                             string condition,
                             MsBuildLocation location)
        {
            Element = element;
            DeclaredIn = declaredIn;
            Type = type;
            Include = include;
            Update = update;
            Remove = remove;
            Metadata = metadata;
            Condition = condition;
            Location = location;
        }

        /// <summary>The item type, the element name, as in <c>PackageReference</c>.</summary>
        public string Type { get; }

        public string? Include { get; }

        public string? Update { get; }

        public string? Remove { get; }

        /// <summary>What the item is about: its <c>Include</c>, else its <c>Update</c>, else its <c>Remove</c>.</summary>
        public string Identity => Include ?? Update ?? Remove ?? string.Empty;

        /// <summary>
        /// The metadata, written as attribute (<c>Version="1.0"</c>) or as child element
        /// (<c>&lt;Version&gt;1.0&lt;/Version&gt;</c>); names compare in any casing, as in MSBuild.
        /// </summary>
        public ImmutableDictionary<string, string> Metadata { get; }

        /// <summary>The value of one metadata, null when the item does not set it.</summary>
        public string? MetadataOf(string name)
        {
            return Metadata.TryGetValue(name, out var value) ? value : null;
        }

        /// <summary>The <c>Version</c> metadata, the one most rules ask for.</summary>
        public string? Version => MetadataOf("Version");

        /// <summary>The <c>VersionOverride</c> metadata of a <c>PackageReference</c> under central package management.</summary>
        public string? VersionOverride => MetadataOf("VersionOverride");

        /// <summary>The condition the item depends on, its own or its group's. Empty when there is none.</summary>
        public string Condition { get; }

        public bool IsConditional => Condition.Length > 0;

        public MsBuildFile DeclaredIn { get; }

        public MsBuildLocation Location { get; }

        public XElement Element { get; }

        public override string ToString()
        {
            return Element.ToString(SaveOptions.DisableFormatting);
        }
    }
}
