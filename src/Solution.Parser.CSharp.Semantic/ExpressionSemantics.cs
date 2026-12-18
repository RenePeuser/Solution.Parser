namespace Solution.Parser.CSharp
{
    /// <summary>
    /// The type of any expression, as the compiler sees it. Like the other members of this package they only
    /// answer for code parsed with <c>ParseMode.WithSymbols</c> and throw anywhere else rather than guess.
    /// Without symbols, <see cref="Expression.IsTypeNameOf{T}"/> still answers whether the expression is the
    /// written name of a type, and <see cref="Expression.TypeReference"/> knows the type that <c>new Foo()</c>,
    /// a cast or <c>typeof</c> write down.
    /// </summary>
    public static class ExpressionSemantics
    {
        extension(Expression expression)
        {
            /// <summary>
            /// The type the value of the expression has, as the compiler sees it: <c>DateTime</c> for
            /// <c>order.Created</c>, for a parameter, a local declared with <c>var</c> or the result of a call.
            /// For a target typed <c>new()</c>, a lambda or a <c>null</c>, the type it is converted to. Null when
            /// the compiler knows no type, as for a namespace or code that does not compile.
            /// </summary>
            public TypeReference? Type => ExpressionTypeResolver.TypeOf(expression, "expression.Type");

            /// <summary>
            /// True when the value of the expression is a <typeparamref name="T"/>, as the compiler sees it, matched
            /// like <see cref="TypeReference.Is{T}"/>: <c>order.Created</c> is a <c>DateTime</c> when <c>Created</c> is
            /// declared as one. For the written name of a type, the <c>DateTime</c> of <c>DateTime.Now</c>, see
            /// <see cref="Expression.IsTypeNameOf{T}"/>.
            /// </summary>
            /// <example>
            /// <code>
            /// from expression in trees.AllExpressions
            /// where expression.Kind == ExpressionKind.MemberAccess &amp;&amp; expression.Is&lt;DateTime&gt;()
            /// select $"{expression.Location}: {expression.SourceCode} is a DateTime, use DateTimeOffset";
            /// </code>
            /// </example>
            public bool Is<T>()
            {
                return ExpressionTypeResolver.TypeOf(expression, "expression.Is<T>()")?.Is<T>() == true;
            }

            /// <summary><see cref="Is{T}"/> by type name, as in <c>expression.Is("DateTime")</c>, matched like <see cref="TypeReference.Is(string)"/>.</summary>
            public bool Is(string typeName)
            {
                return ExpressionTypeResolver.TypeOf(expression, "expression.Is(typeName)")?.Is(typeName) == true;
            }
        }
    }
}
