/*
 * Copyright (c) 2025, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

namespace Hl7.Cql.CqlToElm.Test
{
    internal static class SkippedTests
    {
        internal static Dictionary<string, string> DoesNotCompile = new()
        {


            { "Decimal10Pow28ToZeroOneStepDecimalMaxValue", "The expected value 9999999999999999999999999999.99999999 has 36 significant digits, more than a .NET decimal holds exactly, so that literal does not translate; it also exceeds the maximum Decimal 99999999999999999999.99999999 (Appendix B, Maximum), and the specification sets 28 digits as a minimum precision, not a maximum. The operand literal 10^27 translates, with a warning that it is above that maximum. See cqframework/cql-tests#145." },
            { "DecimalPos10Pow28ToZeroOneStepDecimalMaxValue", "The expected value 9999999999999999999999999999.99999999 has 36 significant digits, more than a .NET decimal holds exactly, so that literal does not translate; it also exceeds the maximum Decimal 99999999999999999999.99999999 (Appendix B, Maximum), and the specification sets 28 digits as a minimum precision, not a maximum. The operand literal 10^27 translates, with a warning that it is above that maximum. See cqframework/cql-tests#145." },
            { "DecimalNeg10Pow28ToZeroOneStepDecimalMinValue", "The expected value -9999999999999999999999999999.99999999 has 36 significant digits, more than a .NET decimal holds exactly, so that literal does not translate; it also lies below the minimum Decimal -99999999999999999999.99999999 (Appendix B, Minimum), and the specification sets 28 digits as a minimum precision, not a maximum. The operand literal 10^27 translates, with a warning that it is above the maximum in magnitude. See cqframework/cql-tests#145." },

            { "ExpandPer0D1", "Signals CqlExpandFractionalPerError: a per with a fractional component is not compatible with an Integer interval (Appendix B, Expand: the per must be \"compatible with the interval point type\"). The expected Decimal intervals come from an example of the section that is reported as incorrect (FHIR-58705); cqframework/cql-tests#249 changes the test to expect the error." },

            { "TestMaxIntervalExceptNull", "Except over two Interval<Any> operands is ambiguous with every typed interval overload (#1627)." },
            { "ExpandListWithNull", "Expand over a List<Any> operand is ambiguous with every typed interval overload (#1627)." },
            { "ExpandEmptyList", "Expand over a List<Any> operand is ambiguous with every typed interval overload (#1627)." },
            { "ExpandNull", "Expand over an Any operand is ambiguous with every typed interval overload (#1627)." },
            { "ExpandPer0D1IntervalOverload", "Signals CqlExpandFractionalPerError: a per with a fractional component is not compatible with an Integer interval (Appendix B, Expand: the per must be \"compatible with the interval point type\"). The expected Decimal points are extrapolated from an example of the section that is reported as incorrect (FHIR-58705); cqframework/cql-tests#249 changes the test to expect the error." },

            { "ContainsIsAlsoFalse", "An untyped null list argument does not resolve to the list Contains overload (#2039); Appendix B, List Operators, Contains: the result is false." },
            { "InIsAlsoFalse", "An untyped null list argument does not resolve to the list In overload (#2039); Appendix B, List Operators, In: the result is false." },
        };

        internal static Dictionary<string, string> DoesNotMatchExpectation = new()
        {
            { "HighBoundaryDecimal", "Returns 1.58750000: a Decimal boundary is half a step either side of the last digit given (CQL 2.0 Reference, HighBoundary: HighBoundary(1.587) // 1.58750000); the suite still expects the value of the earlier example, which cqframework/cql-tests#254 corrects. See DecimalBoundaryIsHalfAStepEitherSide in FirelyAdditionsTest.xml." },
            { "HighBoundaryNullPrecision", "Returns 1.58888500: a Decimal boundary is half a step either side of the last digit given (CQL 2.0 Reference, HighBoundary: HighBoundary(1.587) // 1.58750000); the suite still expects the value of the earlier example, which cqframework/cql-tests#254 corrects. See DecimalBoundaryIsHalfAStepEitherSide in FirelyAdditionsTest.xml." },
            { "LowBoundaryDecimal", "Returns 1.58650000: a Decimal boundary is half a step either side of the last digit given (CQL 2.0 Reference, LowBoundary: LowBoundary(1.587, 8) // 1.58650000); the suite still expects the value of the earlier example, which cqframework/cql-tests#254 corrects. See DecimalBoundaryIsHalfAStepEitherSide in FirelyAdditionsTest.xml." },
            { "LowBoundaryNullPrecision", "Returns 1.58887500: a Decimal boundary is half a step either side of the last digit given (CQL 2.0 Reference, LowBoundary: LowBoundary(1.587, 8) // 1.58650000); the suite still expects the value of the earlier example, which cqframework/cql-tests#254 corrects. See DecimalBoundaryIsHalfAStepEitherSide in FirelyAdditionsTest.xml." },
            { "TestCollapseNull", "Returns { Interval(null, null) } where the suite expects { }; Appendix B, Collapse: \"If the list of intervals contains a single interval, the result is a list with that interval.\" The rule that an interval with an open null boundary contributes nothing is only in Expand. See https://github.com/cqframework/cql-tests/pull/247." },
            { "DateTimeDurationBetweenUncertainDiv", "Expects an error, but dividing one uncertain Integer by another gives the range of the quotients, Interval[ 1, 11 ] here: see UncertainDiv in FirelyAdditionsTest.xml and https://github.com/cqframework/cql-tests/issues/218." },
            { "ReplaceMatchesSpaces", "Returns 'All\\$that...': .NET keeps backslash escapes in the Regex.Replace substitution literally, unlike Java's Matcher." },




            { "SubstringEmptyAnd0", "Returns null for a startIndex equal to the string's length; the suite expects ''. The specification is ambiguous: Appendix B, Substring leaves \"out of range\" undefined, the Developer's Guide, String Operators says null only when the index is \"greater than the length of the string\", and the suite's own SubstringAB2 expects null for the same situation. See cqframework/cql-tests#149." },
            { "TestIntersectNull", "The expected result, Interval[5, null), has a null boundary, so comparing it with CQL Equal is null and cannot confirm it; CoreTests.IntervalIntersectNullBoundaryTests checks the boundaries directly." },
        };
    }


}
