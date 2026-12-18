using System;
using System.Collections.Immutable;
using System.Diagnostics;
using System.Linq;

namespace Solution.Parser.CSharp
{
    /// <summary>
    /// A method call as written in a body, as in <c>Client.AssertPostAsync("..", "..", true)</c>.
    /// </summary>
    /// <remarks>
    /// This is what the syntax tells: the name, the receiver and the arguments in source order. Which
    /// method is meant and which parameter an argument binds to needs symbols, see the semantic
    /// package.
    /// </remarks>
    [DebuggerDisplay("{SourceCode}")]
    public record Invocation : DeclarationBase
    {
        /// <summary>The expression the method is called on, <c>Client</c> in <c>Client.Go()</c>; null for a plain <c>Go()</c>.</summary>
        public string? Target { get; init; }

        public ImmutableList<InvocationArgument> Arguments { get; init; } = ImmutableList<InvocationArgument>.Empty;

        /// <summary>The explicit type arguments, <c>int</c> in <c>Go&lt;int&gt;()</c>.</summary>
        public ImmutableList<string> TypeArguments { get; init; } = ImmutableList<string>.Empty;

        /// <summary>
        /// The explicit type arguments taken apart, see <see cref="TypeReference"/>: <c>call.TypeArgumentTypes[0].Is&lt;User&gt;()</c>
        /// for <c>Produces&lt;User&gt;(200)</c>. <see cref="TypeArguments"/> is the same as text.
        /// </summary>
        public ImmutableList<TypeReference> TypeArgumentTypes { get; init; } = ImmutableList<TypeReference>.Empty;

        /// <summary>
        /// The call without the call it is chained on, with its own location: <c>.Produces&lt;T&gt;(401)</c> of
        /// <c>app.MapGet(...).Produces&lt;T&gt;(401)</c>, whose <see cref="CodeElement.Location"/> spans the whole
        /// chain up to it. A call that is not made on another call is its own segment. A finding about one call
        /// of a chain points here, and a fix replaces exactly this text.
        /// </summary>
        public CodePart Segment => Spans?.Header(FilePath) ?? new CodePart
        {
            SourceCode = SourceCode,
            FilePath = FilePath,
            Location = Location
        };

        /// <summary>
        /// The arguments as written, without the parentheses and with their own location: <c>x, cancellationToken: token</c>
        /// in <c>Go(x, cancellationToken: token)</c>, empty for <c>Go()</c>. Names, <c>ref</c>, <c>out</c> and line
        /// breaks stay as written, so a fix can pass them on unchanged.
        /// </summary>
        /// <example><c>ShouldBe = $"await Task.Delay({call.ArgumentList}, cancellationToken)"</c></example>
        public CodePart ArgumentList => Spans?.Arguments(FilePath) ?? new CodePart
        {
            SourceCode = string.Join(", ", Arguments.Select(a => a.Expression)),
            FilePath = FilePath,
            Location = Location
        };

        /// <summary>
        /// True when this is a call of a method of <typeparamref name="T"/> made on the type itself, as
        /// <c>Thread.Sleep(100)</c>, <c>System.Threading.Thread.Sleep(100)</c> or <c>global::System.Threading.Thread.Sleep(100)</c>
        /// for <c>call.Calls&lt;Thread&gt;(nameof(Thread.Sleep))</c>. Without names any method of the type counts.
        /// </summary>
        /// <remarks>
        /// Goes by what is written, matching like <see cref="Expression.IsTypeNameOf{T}"/>: a call on a variable of
        /// the type, <c>thread.Join()</c>, or a call through <c>using static</c> needs symbols.
        /// </remarks>
        public bool Calls<T>(params string[] names)
        {
            return Calls(ClrTypeName.Of<T>(), names);
        }

        /// <summary>
        /// <see cref="Calls{T}"/> for a static class, which cannot be a type argument:
        /// <c>call.Calls(typeof(Parallel), nameof(Parallel.ForEach))</c>, <c>call.Calls(typeof(File))</c>.
        /// </summary>
        public bool Calls(Type type,
                          params string[] names)
        {
            return Calls(ClrTypeName.Of(type), names);
        }

        /// <summary><see cref="Calls{T}"/> by type name, as in <c>Calls("Thread", "Sleep")</c>; a namespace only has to agree when both sides write one.</summary>
        public bool Calls(string typeName,
                          params string[] names)
        {
            return (names.Length == 0 || names.Contains(Name, StringComparer.Ordinal)) && TypeNames.Name(Target, typeName);
        }

        /// <summary>
        /// True when this is a call made on a static member of <paramref name="type"/>, as <c>Console.Out.WriteLine(x)</c>
        /// or <c>Console.Error.Write(x)</c> for <c>call.CallsOnMemberOf(typeof(Console))</c>; <see cref="Calls(Type, string[])"/>
        /// is for a call on the type itself. Without names any method counts.
        /// </summary>
        /// <remarks>Goes by what is written, like <see cref="Calls{T}"/>: a call on a variable that holds <c>Console.Out</c> needs symbols.</remarks>
        public bool CallsOnMemberOf(Type type,
                                    params string[] names)
        {
            var target = Target?.Trim().TrimEnd('!', '?');
            var dot = target?.LastIndexOf('.') ?? -1;

            return dot > 0 &&
                   (names.Length == 0 || names.Contains(Name, StringComparer.Ordinal)) &&
                   TypeNames.Name(target![..dot].TrimEnd('!', '?'), ClrTypeName.Of(type));
        }

        /// <summary>
        /// The name the call is made on, without <c>this.</c>, <c>!</c> or <c>?</c>: <c>client</c> for
        /// <c>client.GetAsync()</c>, <c>this._client!.GetAsync()</c> or <c>_factory.client?.GetAsync()</c>.
        /// Null when the call is made on no name: a plain <c>Go()</c>, a call result, an expression in parentheses.
        /// </summary>
        public string? ReceiverName
        {
            get
            {
                var target = Target?.Trim().TrimEnd('!', '?');

                if (string.IsNullOrEmpty(target) || target.EndsWith(')') || target.EndsWith(']'))
                {
                    return null;
                }

                var name = target[(target.LastIndexOf('.') + 1)..].TrimEnd('!', '?');

                return name.Length > 0 && (char.IsLetter(name[0]) || name[0] is '_' or '@') && name.All(c => char.IsLetterOrDigit(c) || c is '_' or '@')
                           ? name.TrimStart('@')
                           : null;
            }
        }

        /// <summary>True for a call through <c>?.</c>.</summary>
        public bool IsConditional { get; init; }

        /// <summary>
        /// The call whose result this call is made on, <c>MapGet(...)</c> for <c>WithName</c> in
        /// <c>app.MapGet(...).WithName("x")</c>; null when the call is not made on another call.
        /// It is the same instance the member's <c>Invocations</c> holds.
        /// </summary>
        public Invocation? Receiver { get; init; }

        /// <summary>The chain up to and including this call, first call first: <c>MapGet</c>, <c>WithName</c>.</summary>
        public ImmutableList<Invocation> ChainUpToHere()
        {
            var calls = new System.Collections.Generic.List<Invocation>();

            for (var call = this; call is not null; call = call.Receiver)
            {
                calls.Add(call);
            }

            calls.Reverse();

            return calls.ToImmutableList();
        }
    }

    /// <summary>One argument of an <see cref="Invocation"/>.</summary>
    [DebuggerDisplay("{Expression}")]
    public record InvocationArgument
    {
        /// <summary>The position in the argument list, zero based.</summary>
        public required int Ordinal { get; init; }

        /// <summary>The name of a named argument, <c>writeResponse</c> in <c>writeResponse: true</c>; null when passed by position.</summary>
        public string? Name { get; init; }

        /// <summary>The expression as written, without name and without <c>ref</c>, <c>out</c> or <c>in</c>.</summary>
        public required string Expression { get; init; }

        /// <summary>
        /// The argument classified, see <see cref="CSharp.Expression"/>: a string literal with its value,
        /// a lambda, a <c>nameof</c>, a <c>typeof</c>, ... <see cref="Expression"/> is the same as text.
        /// </summary>
        public Expression? ValueExpression { get; init; }

        /// <summary>What kind of expression is passed; <see cref="ExpressionKind.Other"/> when unknown.</summary>
        public ExpressionKind Kind => ValueExpression?.Kind ?? ExpressionKind.Other;

        /// <summary>The value of a literal or <c>nameof</c>, see <see cref="Expression.LiteralValue"/>.</summary>
        public object? LiteralValue => ValueExpression?.LiteralValue;

        /// <summary>The text of a string literal or <c>nameof</c>, without quotes and escapes; null for anything else.</summary>
        public string? StringValue => ValueExpression?.StringValue;

        public ArgumentRefKind RefKind { get; init; }

        public CodeLocation Location { get; init; } = CodeLocation.None;

        public bool IsNamed => Name is not null;
    }

    public enum ArgumentRefKind
    {
        None,

        Ref,

        Out,

        In
    }

    public static class InvocationListExtensions
    {
        /// <summary>
        /// The argument given with <c>name:</c>. The syntax alone cannot tell which parameter a
        /// positional argument binds to; with symbols loaded, <c>BoundArgument</c> can.
        /// </summary>
        public static InvocationArgument? NamedArgument(this Invocation invocation,
                                                        string name)
        {
            return invocation.Arguments.FirstOrDefault(a => a.Name == name);
        }
    }
}
