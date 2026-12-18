using System.Diagnostics;
using System.IO;

namespace Solution.Parser.Project
{
    /// <summary>
    /// One declaration of a property in a <c>PropertyGroup</c> of an MSBuild file, as written: conditions are
    /// not evaluated, they are only reported through <see cref="Condition"/>. Only data; <c>IsTrue</c>,
    /// <c>Values</c> and <c>IsConditional</c> are <see cref="MsBuildExtensions"/>.
    /// </summary>
    /// <param name="Name">The property name, as in <c>TargetFramework</c>.</param>
    /// <param name="Value">The value with surrounding whitespace trimmed, as MSBuild reads it.</param>
    /// <param name="Condition">
    /// The condition the declaration depends on: its own, its group's, or a <c>When</c> it sits in. Empty
    /// when there is none.
    /// </param>
    /// <param name="Location">Where it sits in its file.</param>
    /// <param name="DeclaredIn">The file that declares it: a csproj, Directory.Build.props, Directory.Build.targets, ...</param>
    [DebuggerDisplay("{Name} = {Value} ({DeclaredIn.Name})")]
    public sealed record MsBuildProperty(string Name,
                                         string Value,
                                         string Condition,
                                         MsBuildLocation Location,
                                         FileInfo DeclaredIn);
}
