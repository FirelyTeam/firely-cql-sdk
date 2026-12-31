/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

#nullable enable

using System.Globalization;
using System.Xml;

namespace Hl7.Cql.Elm
{
    /// <summary>
    /// Decides the result type of a <see cref="Power"/> over Integer or Long operands. A power with an exponent of
    /// zero or more is a whole number, and a power with a negative exponent is a fraction, so one result type cannot
    /// hold both. The exponent decides: a constant of zero or more keeps the Integer or Long result, and every other
    /// exponent makes the power a Decimal one.
    /// </summary>
    internal static class WholeNumberPower
    {
        /// <summary>Whether <paramref name="expression"/> is typed as Integer or Long.</summary>
        public static bool IsWholeNumber(Expression? expression) =>
            IsTyped(expression, SystemTypes.IntegerType) || IsTyped(expression, SystemTypes.LongType);

        /// <summary>Whether <paramref name="expression"/> is typed as the named type <paramref name="expected"/>.</summary>
        public static bool IsTyped(Expression? expression, NamedTypeSpecifier expected) =>
            expression?.resultTypeSpecifier is { } specifier
                ? specifier is NamedTypeSpecifier named && SameName(named.name, expected.name)
                : SameName(expression?.resultTypeName, expected.name);

        // ELM writes a type name as "{namespace}name". A reader keeps that text as the local name or splits it.
        private static bool SameName(XmlQualifiedName? left, XmlQualifiedName right) =>
            left is not null && Text(left) == Text(right);

        private static string Text(XmlQualifiedName name) =>
            string.IsNullOrEmpty(name.Namespace) ? name.Name : $"{{{name.Namespace}}}{name.Name}";

        /// <summary>
        /// The sign of <paramref name="exponent"/> when it is a constant: 1 for zero or more, -1 for a negative value.
        /// It is <see langword="null"/> for an exponent whose value is known only when the expression is evaluated.
        /// A constant is an Integer or Long literal, a negated one, <c>minimum</c> or <c>maximum</c> of these types,
        /// or one of these converted to Long. The null literal counts as zero or more.
        /// </summary>
        public static int? ConstantSign(Expression? exponent) => exponent switch
        {
            Literal literal when long.TryParse(literal.value?.TrimEnd('L'), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var value) =>
                value < 0 ? -1 : 1,
            Negate { operand: Literal } negate => ConstantSign(negate.operand) is { } sign && !IsZero((Literal)negate.operand) ? -sign : 1,
            MaxValue => 1,
            MinValue => -1,
            ToLong toLong => ConstantSign(toLong.operand),
            // The result of a power with a null exponent is null, which every result type holds.
            Null or As { operand: Null } => 1,
            _ => null,
        };

        private static bool IsZero(Literal literal) =>
            long.TryParse(literal.value?.TrimEnd('L'), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var value) && value == 0;

        /// <summary>
        /// Makes <paramref name="power"/> a Decimal power: each Integer or Long operand is converted to Decimal, and
        /// the result type is Decimal.
        /// </summary>
        public static Power ToDecimalPower(Power power)
        {
            power.operand = [.. power.operand.Select(operand =>
                IsTyped(operand, SystemTypes.DecimalType)
                    ? operand
                    : new ToDecimal { operand = operand, locator = operand.locator }.WithResultType(SystemTypes.DecimalType))];
            return power.WithResultType(SystemTypes.DecimalType);
        }
    }
}
