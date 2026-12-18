using System;
using System.Diagnostics;

namespace Solution.Parser.CSharp
{
    /// <summary>
    /// A <c>Target.Name</c> in a body, as in <c>DateTime.Now</c>, <c>_logger.LogInformation</c> or
    /// <c>user?.Name</c>. A chain <c>a.b.c</c> reports <c>a.b</c> and <c>a.b.c</c>.
    /// </summary>
    /// <example>
    /// <code>
    /// from access in method.MemberAccesses
    /// where access.Target == "DateTime" &amp;&amp; access.Name is "Now" or "UtcNow"
    /// select $"{access.Location}: inject TimeProvider instead";
    /// </code>
    /// </example>
    [DebuggerDisplay("{SourceCode}")]
    public sealed record MemberAccess : CodeElement
    {
        private readonly SourceSlice _targetSlice;

        /// <summary>What the member is accessed on, as written: <c>DateTime</c>, <c>this._logger</c>, <c>GetUser()</c>.</summary>
        public string Target
        {
            get => field ??= _targetSlice.ToString();

            init;
        }

        /// <summary>Sets <see cref="Target"/> by its node, cut out on first use; in a chain a.b.c.d the targets overlap.</summary>
        internal Microsoft.CodeAnalysis.SyntaxNode TargetNode
        {
            init => _targetSlice = SourceSlice.Of(value);
        }

        /// <summary>The accessed member, without type arguments.</summary>
        public required string Name { get; init; }

        /// <summary>True when the member is called right away, as <c>NewGuid</c> in <c>Guid.NewGuid()</c>.</summary>
        public bool IsInvoked { get; init; }

        /// <summary>True for an access through <c>?.</c>.</summary>
        public bool IsConditional { get; init; }

        /// <summary>
        /// True when this is a member of <typeparamref name="T"/> read on the type itself, as <c>DateTime.Now</c>,
        /// <c>System.DateTime.Now</c> or <c>global::System.DateTime.Now</c> for
        /// <c>access.Is&lt;DateTime&gt;(nameof(DateTime.Now), nameof(DateTime.UtcNow))</c>. Without names any member of the type counts.
        /// </summary>
        /// <remarks>Goes by what is written, matching like <see cref="Expression.IsTypeNameOf{T}"/>: a member read on a variable of the type needs symbols.</remarks>
        public bool Is<T>(params string[] names)
        {
            return Is(ClrTypeName.Of<T>(), names);
        }

        /// <summary>
        /// <see cref="Is{T}"/> for a static class, which cannot be a type argument:
        /// <c>access.Is(typeof(Environment), nameof(Environment.MachineName))</c>.
        /// </summary>
        public bool Is(Type type,
                       params string[] names)
        {
            return Is(ClrTypeName.Of(type), names);
        }

        /// <summary><see cref="Is{T}"/> by type name, as in <c>Is("DateTime", "Now")</c>; a namespace only has to agree when both sides write one.</summary>
        public bool Is(string typeName,
                       params string[] names)
        {
            return (names.Length == 0 || Array.IndexOf(names, Name) >= 0) && TypeNames.Name(Target, typeName);
        }

        /// <summary>
        /// Equal by what the access says, not by how far its text was cut out yet; the generated
        /// equality would compare the cached target and the file text it is cut from.
        /// </summary>
        public bool Equals(MemberAccess? other)
        {
            return base.Equals(other) &&
                   Name == other.Name &&
                   IsInvoked == other.IsInvoked &&
                   IsConditional == other.IsConditional &&
                   Target == other.Target;
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(base.GetHashCode(), Name);
        }
    }
}
