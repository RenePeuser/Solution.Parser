using System.Collections.Immutable;
using System.Diagnostics;
using System.IO;

namespace Solution.Parser.Project
{
    /// <summary>
    /// An MSBuild file read as written: a csproj, a Directory.Build.props or .targets, a Directory.Packages.props
    /// or any imported props file. Nothing is evaluated: properties keep their <c>$(...)</c>, conditions are
    /// reported, not decided. What one project ends up with is <see cref="ProjectFile.Property"/>.
    /// Only data; asking it things (<c>Property</c>, <c>ItemsOf</c>, ...) is <see cref="MsBuildExtensions"/>.
    /// </summary>
    /// <param name="FileInfo">The file itself.</param>
    /// <param name="Sdk">The <c>Sdk</c> of the project element, as in <c>Microsoft.NET.Sdk.Web</c>; empty when there is none.</param>
    /// <param name="Properties">
    /// Every property declaration in document order, conditional ones included. Properties set inside a
    /// <c>Target</c> are not part of the evaluation and left out.
    /// </param>
    /// <param name="Items">Every item in document order, conditional ones included, items inside a <c>Target</c> left out.</param>
    /// <param name="Imports">Every import in document order.</param>
    [DebuggerDisplay("{FileInfo}")]
    public sealed record MsBuildFile(FileInfo FileInfo,
                                     string Sdk,
                                     ImmutableList<MsBuildProperty> Properties,
                                     ImmutableList<MsBuildItem> Items,
                                     ImmutableList<Import> Imports);
}
