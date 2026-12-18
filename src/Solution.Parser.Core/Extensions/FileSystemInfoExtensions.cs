using System.IO;
using Argument.Check;
using FileSystem.Abstraction;

namespace Solution.Parser.Core
{
    /// <summary>
    /// Shared file helpers. Public because every parser package uses them across the assembly
    /// boundary; while everything lived in one assembly they could be internal.
    /// </summary>
    public static class FileSystemInfoExtensions
    {
        public static bool NotExists(this FileSystemInfo fileSystemInfo)
        {
            Throw.IfNull(fileSystemInfo);

            return !fileSystemInfo.Exists;
        }

        /// <summary>
        /// The nearest file with one of the <paramref name="fileNames"/> in <paramref name="directory"/> or a folder
        /// above, the way the dotnet tools find a global.json, an .editorconfig or a nuget.config. Within one
        /// folder the names are tried in the order given. Null when there is none up to the root.
        /// </summary>
        public static System.IO.FileInfo? NearestFile(this System.IO.DirectoryInfo directory,
                                                      params string[] fileNames)
        {
            Throw.IfNull(directory);
            Throw.IfNull(fileNames);

            for (var current = directory; current is not null; current = current.Parent)
            {
                foreach (var fileName in fileNames)
                {
                    var file = new System.IO.FileInfo(Path.Combine(current.FullName, fileName));

                    if (file.Exists)
                    {
                        return file;
                    }
                }
            }

            return null;
        }

        public static string FileNameWithoutExtension(this FileSystemInfo fileSystemInfo)
        {
            Throw.IfNull(fileSystemInfo);

            // Only the last extension: Replace dropped every occurrence and threw for a name without one.
            return Path.GetFileNameWithoutExtension(fileSystemInfo.Name);
        }

        public static string FileNameWithoutExtension(this IFileSystemInfo fileSystemInfo)
        {
            Throw.IfNull(fileSystemInfo);

            // Only the last extension: Replace dropped every occurrence and threw for a name without one.
            return Path.GetFileNameWithoutExtension(fileSystemInfo.Name);
        }
    }
}
