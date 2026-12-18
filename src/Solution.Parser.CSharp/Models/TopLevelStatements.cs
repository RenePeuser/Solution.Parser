using System.Diagnostics;

namespace Solution.Parser.CSharp
{
    /// <summary>
    /// The top level statements of the program entry file, as the member the compiler makes of them: its
    /// <c>Main</c>. It answers every question a method body does (<see cref="MemberWithBody.Invocations"/>,
    /// <see cref="MemberWithBody.Awaits"/>, <see cref="MemberWithBody.LocalVariables"/>, ...) and is part of
    /// <see cref="CSharpSyntaxTree.MembersWithBody"/>, so a rule about bodies covers <c>Program.cs</c> without
    /// a case of its own.
    /// </summary>
    [DebuggerDisplay("{Name}")]
    public sealed record TopLevelStatements : MemberWithBody;
}
