using System;
using System.Collections.Immutable;
using System.Diagnostics;
using System.Linq;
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
                             MsBuildFile declaredIn)
        {
            Element = element;
            DeclaredIn = declaredIn;
            Condition = MsBuildConditions.Of(element);
            Location = MsBuildLocation.Of(element, declaredIn.Path);

            Metadata = (from attribute in element.Attributes()
                        where !ItemAttributes.Contains(attribute.Name.LocalName)
                        select (attribute.Name.LocalName, attribute.Value))
                       .Concat(from child in element.Elements()
                               select (child.Name.LocalName, child.Value.Trim()))
                       .GroupBy(metadata => metadata.LocalName, StringComparer.OrdinalIgnoreCase)
                       .ToImmutableDictionary(group => group.Key, group => group.Last().Item2, StringComparer.OrdinalIgnoreCase);
        }

        private static readonly ImmutableHashSet<string> ItemAttributes =
            ImmutableHashSet.Create(StringComparer.OrdinalIgnoreCase, "Include", "Update",
                                    "Remove", "Exclude", "Condition",
                                    "Label");

        /// <summary>The item type, the element name, as in <c>PackageReference</c>.</summary>
        public string Type => Element.Name.LocalName;

        public string? Include => Element.Attribute("Include")?.Value;

        public string? Update => Element.Attribute("Update")?.Value;

        public string? Remove => Element.Attribute("Remove")?.Value;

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
