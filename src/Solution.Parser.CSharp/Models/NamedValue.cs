using System.Diagnostics;

namespace Solution.Parser.CSharp
{
    /// <summary>
    /// A name in the code that stands for a value of a declared type: a parameter, a local variable, a field
    /// or a property. One list of them answers "which names in this file are an <c>HttpClient</c>?" without
    /// walking parameters, constructors, primary constructors, fields, properties and locals one by one.
    /// </summary>
    [DebuggerDisplay("{Kind} {TypeReference} {Name}")]
    public sealed record NamedValue(string Name,
                                    TypeReference TypeReference,
                                    NamedValueKind Kind,
                                    DeclarationBase Declaration)
    {
        public CodeLocation Location => Declaration.Location;
    }

    public enum NamedValueKind
    {
        /// <summary>A parameter of a method, constructor, primary constructor, local function, indexer or lambda.</summary>
        Parameter,

        LocalVariable,

        Field,

        Property
    }
}
