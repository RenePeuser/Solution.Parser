using System;
using System.Collections.Immutable;
using System.Diagnostics;
using System.Linq;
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
                                 MsBuildFile declaredIn,
                                 string name,
                                 string value,
                                 string condition,
                                 MsBuildLocation location)
        {
            Element = element;
            DeclaredIn = declaredIn;
            Name = name;
            Value = value;
            Condition = condition;
            Location = location;
        }

        /// <summary>The property name, as in <c>TargetFramework</c>.</summary>
        public string Name { get; }

        /// <summary>The value with surrounding whitespace trimmed, as MSBuild reads it.</summary>
        public string Value { get; }

        /// <summary>True when the value is <c>true</c>, in any casing, the way MSBuild compares booleans.</summary>
        public bool IsTrue => Value.Equals("true", StringComparison.OrdinalIgnoreCase);

        /// <summary>
        /// The value as a list, for the properties that hold several separated by <c>;</c>
        /// (<c>TargetFrameworks</c>, <c>NoWarn</c>, <c>DefineConstants</c>): trimmed, without empty entries.
        /// </summary>
        public ImmutableList<string> Values => Value.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToImmutableList();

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
