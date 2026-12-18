using System.Collections.Immutable;
using System.Diagnostics;
using System.IO;

namespace Solution.Parser.Project
{
    /// <summary>
    /// One item in an <c>ItemGroup</c> of an MSBuild file, as written: a <c>PackageReference</c>,
    /// <c>PackageVersion</c>, <c>None</c>, <c>InternalsVisibleTo</c>, ... Conditions are not evaluated. Only
    /// data; <c>Identity</c>, <c>Version</c> and <c>MetadataOf</c> are <see cref="MsBuildExtensions"/>.
    /// </summary>
    /// <param name="Type">The item type, the element name, as in <c>PackageReference</c>.</param>
    /// <param name="Include">The <c>Include</c> attribute, null when there is none.</param>
    /// <param name="Update">The <c>Update</c> attribute, null when there is none.</param>
    /// <param name="Remove">The <c>Remove</c> attribute, null when there is none.</param>
    /// <param name="Metadata">
    /// The metadata, written as attribute (<c>Version="1.0"</c>) or as child element
    /// (<c>&lt;Version&gt;1.0&lt;/Version&gt;</c>); names compare in any casing, as in MSBuild.
    /// </param>
    /// <param name="Condition">The condition the item depends on, its own or its group's. Empty when there is none.</param>
    /// <param name="Location">Where it sits in its file.</param>
    /// <param name="DeclaredIn">The file that declares it.</param>
    [DebuggerDisplay("{Type} {Include} ({DeclaredIn.Name})")]
    public sealed record MsBuildItem(string Type,
                                     string? Include,
                                     string? Update,
                                     string? Remove,
                                     ImmutableDictionary<string, string> Metadata,
                                     string Condition,
                                     MsBuildLocation Location,
                                     FileInfo DeclaredIn);
}
