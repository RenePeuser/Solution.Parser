using System;
using System.Linq;

namespace Solution.Parser.CSharp
{
    /// <summary>Whether a piece of code, as written, names a type: the one place the matching of <c>Calls&lt;T&gt;</c>, <c>Is&lt;T&gt;</c> and <c>IsTypeNameOf&lt;T&gt;</c> lives.</summary>
    internal static class TypeNames
    {
        /// <summary>
        /// True when <paramref name="written"/> is a plain, possibly qualified name of the type: <c>Thread</c>,
        /// <c>System.Threading.Thread</c>, <c>global::System.Threading.Thread</c>, line breaks of a fluent chain
        /// included. A call, an index, a <c>?.</c>, <c>this.</c> or <c>base.</c> is no type name; type arguments are fine, <c>ImmutableList&lt;string&gt;</c> names <c>ImmutableList</c>.
        /// </summary>
        internal static bool Name(string? written,
                                  string typeName)
        {
            Argument.Check.Throw.IfNullOrWhiteSpace(typeName);

            if (string.IsNullOrWhiteSpace(written))
            {
                return false;
            }

            var name = string.Concat(written.Where(c => !char.IsWhiteSpace(c)));

            if (name.StartsWith("global::", StringComparison.Ordinal))
            {
                name = name["global::".Length..];
            }

            return name.Length > 0 &&
                   name.IndexOfAny(NoTypeName) < 0 &&
                   !name.Split('.').Any(part => part is "this" or "base") &&
                   TypeReference.Parse(name).Is(typeName);
        }

        /// <summary>What a call, an index, a <c>?.</c>, a <c>!</c>, a literal or an operator writes, and a type name never does.</summary>
        private static readonly System.Buffers.SearchValues<char> NoTypeName = System.Buffers.SearchValues.Create(['(', ')', '[', ']', '?', '!', '"', '\'', '+', '-', '*', '/', '=', '&', '|', '%', '^', '~', ':']);
    }
}
