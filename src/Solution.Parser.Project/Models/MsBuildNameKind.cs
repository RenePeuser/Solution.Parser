using System;

namespace Solution.Parser.Project
{
    /// <summary>
    /// The kinds of names <see cref="MsBuildNames"/> groups, one flag per nested class of the same name.
    /// A parameter accepts one or several of them, see <see cref="MsBuildNameAttribute"/>.
    /// </summary>
    [Flags]
    public enum MsBuildNameKind
    {
        None = 0,

        /// <summary><see cref="MsBuildNames.File"/>.</summary>
        File = 1,

        /// <summary><see cref="MsBuildNames.Element"/>.</summary>
        Element = 2,

        /// <summary><see cref="MsBuildNames.Attribute"/>.</summary>
        Attribute = 4,

        /// <summary><see cref="MsBuildNames.Item"/>.</summary>
        Item = 8,

        /// <summary><see cref="MsBuildNames.Property"/>.</summary>
        Property = 16,

        /// <summary><see cref="MsBuildNames.Metadata"/>.</summary>
        Metadata = 32,
    }
}
