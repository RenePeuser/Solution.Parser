using System.Collections.Immutable;
using System.Diagnostics;

namespace Solution.Parser.CSharp
{
    [DebuggerDisplay("{Name}")]
    public record LocalFunction : MemberWithBody
    {
        public required string ReturnParameter { get; init; }


        public ImmutableList<TypeParameter> TypeParameters { get; init; } = ImmutableList<TypeParameter>.Empty;

        public bool IsGeneric => !TypeParameters.IsEmpty;

        /// <summary>Kept as the previous name for <see cref="CodeElement.SourceCode"/>.</summary>
        public string LocalFunctionValue => SourceCode;

        /// <summary>Kept as the previous name for <see cref="MemberWithBody.Body"/>.</summary>
        public string LocalFunctionBody => Body;
    }
}
