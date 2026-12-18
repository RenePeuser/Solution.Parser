using System;
using System.Diagnostics;
using System.Xml.Linq;

namespace Solution.Parser.Project
{
    /// <summary>
    /// One declaration of a property in a <c>PropertyGroup</c> of an MSBuild file, as written: conditions are
    /// not evaluated, they are only reported through <see cref="IsConditional"/>.
    /// </summary>
    [DebuggerDisplay("{Name} = {Value} ({DeclaredIn.Name})")]
    public sealed class MsBuildProperty
    {
        internal MsBuildProperty(XElement element,
                                 MsBuildFile declaredIn)
        {
            Element = element;
            DeclaredIn = declaredIn;
            Condition = MsBuildConditions.Of(element);
            Location = MsBuildLocation.Of(element, declaredIn.Path);
        }

        /// <summary>The property name, as in <c>TargetFramework</c>.</summary>
        public string Name => Element.Name.LocalName;

        /// <summary>The value with surrounding whitespace trimmed, as MSBuild reads it.</summary>
        public string Value => Element.Value.Trim();

        /// <summary>True when the value is <c>true</c>, in any casing, the way MSBuild compares booleans.</summary>
        public bool IsTrue => Value.Equals("true", StringComparison.OrdinalIgnoreCase);

        /// <summary>
        /// The condition the declaration depends on: its own, its group's, or a <c>When</c> it sits in. Empty
        /// when there is none.
        /// </summary>
        public string Condition { get; }

        /// <summary>True when a condition decides whether the declaration applies.</summary>
        public bool IsConditional => Condition.Length > 0;

        /// <summary>The file that declares it: a csproj, Directory.Build.props, Directory.Build.targets, ...</summary>
        public MsBuildFile DeclaredIn { get; }

        public MsBuildLocation Location { get; }

        /// <summary>The element itself, for whatever the typed view does not cover.</summary>
        public XElement Element { get; }

        /// <summary>The declaration as written, as in <c>&lt;Nullable&gt;enable&lt;/Nullable&gt;</c>.</summary>
        public override string ToString()
        {
            return Element.ToString(SaveOptions.DisableFormatting);
        }
    }
}
