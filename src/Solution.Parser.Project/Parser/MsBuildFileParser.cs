using System;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Xml;
using System.Xml.Linq;

namespace Solution.Parser.Project
{
    /// <summary>
    /// Reads an MSBuild document into an <see cref="MsBuildFile"/>. The only place that walks the XML; the
    /// model it returns holds the result and no parsing logic.
    /// </summary>
    internal static class MsBuildFileParser
    {
        internal static MsBuildFile Parse(FileInfo fileInfo,
                                          XDocument document)
        {
            var elements = document.Root is null
                               ? ImmutableList<XElement>.Empty
                               : document.Root.Descendants().Where(element => !IsInTarget(element)).ToImmutableList();

            return new MsBuildFile(fileInfo,
                                   document.Root?.Attribute(MsBuildNames.Attribute.Sdk)?.Value ?? string.Empty,
                                   PropertiesOf(elements, fileInfo),
                                   ItemsOf(elements, fileInfo),
                                   ImportsOf(elements, fileInfo.Directory));
        }

        private static ImmutableList<MsBuildProperty> PropertiesOf(ImmutableList<XElement> elements,
                                                                   FileInfo file)
        {
            return elements.Where(element => element.Parent?.Name.LocalName == MsBuildNames.Element.PropertyGroup)
                           .Select(element => new MsBuildProperty(element.Name.LocalName,
                                                                  element.Value.Trim(),
                                                                  ConditionOf(element),
                                                                  LocationOf(element, file.FullName),
                                                                  file))
                           .ToImmutableList();
        }

        private static ImmutableList<MsBuildItem> ItemsOf(ImmutableList<XElement> elements,
                                                          FileInfo file)
        {
            return elements.Where(element => element.Parent?.Name.LocalName == MsBuildNames.Element.ItemGroup)
                           .Select(element => new MsBuildItem(element.Name.LocalName,
                                                              element.Attribute(MsBuildNames.Attribute.Include)?.Value,
                                                              element.Attribute(MsBuildNames.Attribute.Update)?.Value,
                                                              element.Attribute(MsBuildNames.Attribute.Remove)?.Value,
                                                              MetadataOf(element),
                                                              ConditionOf(element),
                                                              LocationOf(element, file.FullName),
                                                              file))
                           .ToImmutableList();
        }

        private static ImmutableList<Import> ImportsOf(ImmutableList<XElement> elements,
                                                       DirectoryInfo? directory)
        {
            return elements.Where(element => element.Name.LocalName == MsBuildNames.Element.Import)
                           .Select(element =>
                                   {
                                       var project = element.Attribute(MsBuildNames.Attribute.Project)?.Value ?? string.Empty;

                                       return new Import(project,
                                                         element.Attribute(MsBuildNames.Attribute.Condition)?.Value.Trim() ?? string.Empty,
                                                         element.Attribute(MsBuildNames.Attribute.Sdk)?.Value ?? string.Empty,
                                                         ResolveImport(project, directory));
                                   })
                           .ToImmutableList();
        }

        /// <summary>Only what needs no evaluation: a plain path, or one starting with the folder of the importing file.</summary>
        private static FileInfo? ResolveImport(string project,
                                               DirectoryInfo? directory)
        {
            if (directory is null || project.Length == 0)
            {
                return null;
            }

            const string thisFileDirectory = "$(MSBuildThisFileDirectory)";

            var path = project.StartsWith(thisFileDirectory, StringComparison.OrdinalIgnoreCase)
                           ? project[thisFileDirectory.Length..]
                           : project;

            if (path.Contains("$(") || path.Contains("$[") || path.Contains('*'))
            {
                return null;
            }

            try
            {
                var file = new FileInfo(Path.GetFullPath(Path.Combine(directory.FullName, path.Replace('\\', Path.DirectorySeparatorChar))));

                return file.Exists ? file : null;
            }
            catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException)
            {
                return null;
            }
        }

        private static readonly ImmutableHashSet<string> ItemAttributes =
            ImmutableHashSet.Create(StringComparer.OrdinalIgnoreCase, MsBuildNames.Attribute.Include, MsBuildNames.Attribute.Update,
                                    MsBuildNames.Attribute.Remove, MsBuildNames.Attribute.Exclude, MsBuildNames.Attribute.Condition,
                                    MsBuildNames.Attribute.Label);

        /// <summary>Metadata as attribute or child element; the last one of a name wins, names compare in any casing.</summary>
        private static ImmutableDictionary<string, string> MetadataOf(XElement element)
        {
            return (from attribute in element.Attributes()
                    where !ItemAttributes.Contains(attribute.Name.LocalName)
                    select (attribute.Name.LocalName, attribute.Value))
                   .Concat(from child in element.Elements()
                           select (child.Name.LocalName, child.Value.Trim()))
                   .GroupBy(metadata => metadata.LocalName, StringComparer.OrdinalIgnoreCase)
                   .ToImmutableDictionary(group => group.Key, group => group.Last().Item2, StringComparer.OrdinalIgnoreCase);
        }

        private static bool IsInTarget(XElement element)
        {
            return element.Ancestors().Any(ancestor => ancestor.Name.LocalName == MsBuildNames.Element.Target);
        }

        /// <summary>The conditions an element depends on, its own and those of every ancestor, joined with 'and'.</summary>
        private static string ConditionOf(XElement element)
        {
            var conditions = element.AncestorsAndSelf()
                                    .TakeWhile(ancestor => ancestor.Parent is not null)

                                    // An Otherwise has no condition of its own, it applies when no When does
                                    .Select(ancestor => ancestor.Name.LocalName == MsBuildNames.Element.Otherwise ? "otherwise" : ancestor.Attribute(MsBuildNames.Attribute.Condition)?.Value.Trim())
                                    .Where(condition => !string.IsNullOrEmpty(condition))
                                    .Reverse()
                                    .ToList();

            return conditions.Count switch
            {
                0 => string.Empty,
                1 => conditions[0]!,
                _ => string.Join(" and ", conditions.Select(condition => $"({condition})"))
            };
        }

        /// <summary>Line info is only there when the document was loaded with <see cref="LoadOptions.SetLineInfo"/>.</summary>
        private static MsBuildLocation LocationOf(XObject xObject,
                                                  string filePath)
        {
            return xObject is IXmlLineInfo lineInfo && lineInfo.HasLineInfo()
                       ? new MsBuildLocation(filePath, lineInfo.LineNumber, lineInfo.LinePosition)
                       : new MsBuildLocation(filePath, 0, 0);
        }
    }
}
