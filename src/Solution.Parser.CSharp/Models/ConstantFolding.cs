using System;
using System.Globalization;

namespace Solution.Parser.CSharp
{
    /// <summary>
    /// Folds a constant expression of literals the way the compiler does for the common cases: integers as
    /// <c>long</c>, floating point as <c>double</c>, strings, chars and bools. Anything it cannot fold without
    /// symbols, a name or a call, gives null.
    /// </summary>
    internal static class ConstantFolding
    {
        internal static object? Fold(Expression expression)
        {
            try
            {
                return FoldUnchecked(expression);
            }
            catch (ArithmeticException)
            {
                return null;
            }
        }

        private static object? FoldUnchecked(Expression expression)
        {
            return expression.Kind switch
            {
                ExpressionKind.NumericLiteral => Normalize(expression.LiteralValue),
                ExpressionKind.StringLiteral or ExpressionKind.BooleanLiteral or ExpressionKind.CharLiteral => expression.LiteralValue,
                ExpressionKind.Unary when !expression.IsPostfix && expression.Operand is { } operand => Unary(expression.Operator, FoldUnchecked(operand)),
                ExpressionKind.Binary when expression.Left is { } left && expression.Right is { } right => Binary(expression.Operator, FoldUnchecked(left), FoldUnchecked(right)),
                ExpressionKind.Other when expression.Operand is { } wrapped && expression.SourceCode.StartsWith("checked", StringComparison.Ordinal) => FoldUnchecked(wrapped),
                _ => null,
            };
        }

        private static object? Normalize(object? value)
        {
            return value switch
            {
                int or uint or long or short or ushort or byte or sbyte => Convert.ToInt64(value, CultureInfo.InvariantCulture),
                ulong u when u <= long.MaxValue => (long)u,
                float or double or decimal => Convert.ToDouble(value, CultureInfo.InvariantCulture),
                _ => value
            };
        }

        private static object? Unary(string? @operator,
                                     object? operand)
        {
            return (@operator, operand) switch
            {
                ("-", long l) => checked(-l),
                ("-", double d) => -d,
                ("+", long or double) => operand,
                ("~", long l) => ~l,
                ("!", bool b) => !b,
                _ => null
            };
        }

        private static object? Binary(string? @operator,
                                      object? left,
                                      object? right)
        {
            if (left is null || right is null)
            {
                return null;
            }

            if (@operator == "+" && (left is string || right is string))
            {
                return string.Concat(Text(left), Text(right));
            }

            if (left is char lc)
            {
                left = (long)lc;
            }

            if (right is char rc)
            {
                right = (long)rc;
            }

            return (left, right) switch
            {
                (long l, long r) => Integer(@operator, l, r),
                (bool l, bool r) => @operator switch
                {
                    "&&" or "&" => l && r,
                    "||" or "|" => l || r,
                    "^" => l ^ r,
                    "==" => l == r,
                    "!=" => l != r,
                    _ => null
                },
                _ when IsNumber(left) && IsNumber(right) => Real(@operator, Convert.ToDouble(left, CultureInfo.InvariantCulture), Convert.ToDouble(right, CultureInfo.InvariantCulture)),
                _ => null
            };
        }

        private static object? Integer(string? @operator,
                                       long l,
                                       long r)
        {
            return @operator switch
            {
                "+" => checked(l + r),
                "-" => checked(l - r),
                "*" => checked(l * r),
                "/" => r == 0 ? null : l / r,
                "%" => r == 0 ? null : l % r,
                "&" => l & r,
                "|" => l | r,
                "^" => l ^ r,
                "<<" => l << (int)r,
                ">>" => l >> (int)r,
                "==" => l == r,
                "!=" => l != r,
                "<" => l < r,
                ">" => l > r,
                "<=" => l <= r,
                ">=" => l >= r,
                _ => null
            };
        }

        private static object? Real(string? @operator,
                                    double l,
                                    double r)
        {
            return @operator switch
            {
                "+" => l + r,
                "-" => l - r,
                "*" => l * r,
                "/" => l / r,
                "%" => l % r,
                _ => null
            };
        }

        private static bool IsNumber(object value) => value is long or double;

        private static string Text(object value) => Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty;
    }
}
