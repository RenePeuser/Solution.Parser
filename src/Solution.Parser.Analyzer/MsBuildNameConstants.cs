using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace Solution.Parser.Analyzer
{
    /// <summary>
    /// The constants of <c>MsBuildNames</c>, read from the compilation itself so there is no second list to keep in
    /// sync: a nested class per kind (<c>Item</c>, <c>Property</c>, ...), a string constant per name.
    /// </summary>
    public static class MsBuildNameConstants
    {
        public const string NamesTypeName = "Solution.Parser.Project.MsBuildNames";
        public const string AttributeTypeName = "Solution.Parser.Project.MsBuildNameAttribute";

        /// <summary>The constants whose value is <paramref name="name"/>, in the groups the <paramref name="kinds"/> flags name.</summary>
        public static IReadOnlyList<string> Find(INamedTypeSymbol namesType,
                                                 int kinds,
                                                 string name)
        {
            var found = new List<string>();

            foreach (var group in namesType.GetTypeMembers().OrderBy(group => group.Name, StringComparer.Ordinal))
            {
                if (!Takes(kinds, group.Name))
                {
                    continue;
                }

                foreach (var field in group.GetMembers().OfType<IFieldSymbol>())
                {
                    if (field.IsConst && field.ConstantValue is string value && value == name)
                    {
                        found.Add(group.Name + "." + field.Name);
                    }
                }
            }

            return found;
        }

        // The values of MsBuildNameKind, which the analyzer cannot reference: it has to run on any compiler.
        private static bool Takes(int kinds,
                                  string group)
        {
            switch (group)
            {
                case "File": return (kinds & 1) != 0;
                case "Element": return (kinds & 2) != 0;
                case "Attribute": return (kinds & 4) != 0;
                case "Item": return (kinds & 8) != 0;
                case "Property": return (kinds & 16) != 0;
                case "Metadata": return (kinds & 32) != 0;
                default: return false;
            }
        }
    }
}
