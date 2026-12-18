using System.Diagnostics;
using System.IO;

namespace Solution.Parser.Project
{
    /// <summary>An <c>Import</c> of a project file.</summary>
    /// <param name="Project">The <c>Project</c> attribute as written.</param>
    /// <param name="Condition">The <c>Condition</c> of the import as written, empty when there is none. Not evaluated.</param>
    /// <param name="Sdk">The <c>Sdk</c> of an <c>&lt;Import Sdk="..." /&gt;</c>, empty for a plain file import.</param>
    /// <param name="ResolvedFile">
    /// The imported file when <paramref name="Project"/> can be resolved without evaluating MSBuild: a path,
    /// relative to the importing file or starting with <c>$(MSBuildThisFileDirectory)</c>, that exists. Null
    /// for anything else, like <c>GetPathOfFileAbove</c> or other properties.
    /// </param>
    [DebuggerDisplay("{Project}")]
    public sealed record Import(string Project,
                                string Condition = "",
                                string Sdk = "",
                                FileInfo? ResolvedFile = null);
}
