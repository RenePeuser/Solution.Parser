using System;

namespace Solution.Parser.Project
{
    /// <summary>
    /// Marks a string parameter as the name of something MSBuild knows. The analyzer that ships with the
    /// package reports a string literal passed to it when <see cref="MsBuildNames"/> has a constant of that
    /// value in one of the <see cref="Kinds"/>, and offers the constant as the fix.
    /// </summary>
    [AttributeUsage(AttributeTargets.Parameter)]
    public sealed class MsBuildNameAttribute : Attribute
    {
        public MsBuildNameAttribute(MsBuildNameKind kinds)
        {
            Kinds = kinds;
        }

        /// <summary>The groups of <see cref="MsBuildNames"/> the argument is taken from.</summary>
        public MsBuildNameKind Kinds { get; }
    }
}
