using System.Diagnostics;
using System.Xml;
using System.Xml.Linq;

namespace Solution.Parser.Project
{
    /// <summary>
    /// Where a property or an item sits in its MSBuild file. Lines and columns are one based, matching what
    /// an editor shows. <see cref="ToString"/> renders the MSBuild style form, which test runners and IDEs
    /// turn into a clickable link, so a failing rule points straight at the line in the csproj or props.
    /// </summary>
    [DebuggerDisplay("{ToString(),nq}")]
    public record MsBuildLocation(string FilePath,
                                  int Line,
                                  int Column)
    {
        public override string ToString()
        {
            return Line == 0 ? FilePath : $"{FilePath}({Line},{Column})";
        }

        /// <summary>Line info is only there when the document was loaded with <see cref="LoadOptions.SetLineInfo"/>.</summary>
        internal static MsBuildLocation Of(XObject xObject,
                                           string filePath)
        {
            return xObject is IXmlLineInfo lineInfo && lineInfo.HasLineInfo()
                       ? new MsBuildLocation(filePath, lineInfo.LineNumber, lineInfo.LinePosition)
                       : new MsBuildLocation(filePath, 0, 0);
        }
    }
}
