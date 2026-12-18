using System;
using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.IO;
using System.Threading;
using System.Xml.Linq;

namespace Solution.Parser.Project
{
    /// <summary>
    /// Every project of a solution shares the same few Directory.Build files, so each is read once and
    /// handed to all of them. An entry is read again when the file changed on disk (time or length), and
    /// there is one entry per path, so the cache cannot grow beyond the files there are.
    /// </summary>
    internal static class MsBuildFileCache
    {
        private static readonly ConcurrentDictionary<string, Entry> Files = new(StringComparer.OrdinalIgnoreCase);

        internal static MsBuildFile Load(FileInfo fileInfo)
        {
            fileInfo.Refresh();

            var stamp = (fileInfo.LastWriteTimeUtc, fileInfo.Length);

            var entry = Files.AddOrUpdate(fileInfo.FullName,
                                          static (_,
                                                  file) => new Entry(file),
                                          static (_,
                                                  existing,
                                                  file) => existing.Stamp == (file.LastWriteTimeUtc, file.Length) ? existing : new Entry(file),
                                          fileInfo);

            return entry.Stamp == stamp ? entry.File.Value : new Entry(fileInfo).File.Value;
        }

        /// <summary>The nearest file of that name in <paramref name="directory"/> or above.</summary>
        internal static MsBuildFile? Nearest(DirectoryInfo? directory,
                                             string fileName)
        {
            for (; directory is not null; directory = directory.Parent)
            {
                var file = new FileInfo(Path.Combine(directory.FullName, fileName));

                if (file.Exists)
                {
                    return Load(file);
                }
            }

            return null;
        }

        /// <summary>
        /// The nearest file of that name and, as long as one imports the next one above, those too; nearest
        /// first. MSBuild itself only picks the nearest, the rest come in through these imports.
        /// </summary>
        internal static ImmutableList<MsBuildFile> Chain(DirectoryInfo? directory,
                                                         string fileName)
        {
            var chain = ImmutableList.CreateBuilder<MsBuildFile>();

            for (var file = Nearest(directory, fileName); file is not null; file = file.ImportsTheOneAbove ? Nearest(file.FileInfo.Directory?.Parent, fileName) : null)
            {
                chain.Add(file);
            }

            return chain.ToImmutable();
        }

        private sealed class Entry
        {
            internal Entry(FileInfo fileInfo)
            {
                Stamp = (fileInfo.LastWriteTimeUtc, fileInfo.Length);
                var path = fileInfo.FullName;

                File = new Lazy<MsBuildFile>(() => MsBuildFileParser.Parse(new FileInfo(path), XDocument.Load(path, LoadOptions.SetLineInfo)),
                                             LazyThreadSafetyMode.ExecutionAndPublication);
            }

            internal (DateTime, long) Stamp { get; }

            internal Lazy<MsBuildFile> File { get; }
        }
    }
}
