using System.Diagnostics;
using System.IO;

namespace Solution.Parser.Project
{
    [DebuggerDisplay("{Project}")]
    public class Import
    {
        internal Import(string project)
            : this(project, string.Empty, string.Empty, null)
        {
        }

        internal Import(string project,
                        string condition,
                        string sdk,
                        FileInfo? resolvedFile)
        {
            Project = project;
            Condition = condition;
            Sdk = sdk;
            ResolvedFile = resolvedFile;
        }

        public string Project { get; }

        /// <summary>The <c>Condition</c> of the import as written, empty when there is none. Not evaluated.</summary>
        public string Condition { get; }

        /// <summary>The <c>Sdk</c> of an <c>&lt;Import Sdk="..." /&gt;</c>, empty for a plain file import.</summary>
        public string Sdk { get; }

        /// <summary>
        /// The imported file when <see cref="Project"/> can be resolved without evaluating MSBuild: a path, relative
        /// to the importing file or starting with <c>$(MSBuildThisFileDirectory)</c>, that exists. Null for anything
        /// else, like <c>GetPathOfFileAbove</c> or other properties.
        /// </summary>
        public FileInfo? ResolvedFile { get; }
    }
}
