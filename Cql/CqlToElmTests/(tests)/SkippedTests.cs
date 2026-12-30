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
            { "TestCollapseNull", "Collapse over a list of Interval<Any> is ambiguous with every typed interval overload (#1627)." },
            { "CollapseIsNull", "Collapse over an Any operand is ambiguous with every typed interval overload (#1627)." },


            { "Decimal10Pow28ToZeroOneStepDecimalMaxValue", "The expected value 9999999999999999999999999999.99999999 has 36 significant digits, more than a .NET decimal holds exactly, so that literal does not translate; it also exceeds the maximum Decimal 99999999999999999999.99999999 (Appendix B, Maximum), and the specification sets 28 digits as a minimum precision, not a maximum. The operand literal 10^27 translates, with a warning that it is above that maximum. See cqframework/cql-tests#145." },
            { "DecimalPos10Pow28ToZeroOneStepDecimalMaxValue", "The expected value 9999999999999999999999999999.99999999 has 36 significant digits, more than a .NET decimal holds exactly, so that literal does not translate; it also exceeds the maximum Decimal 99999999999999999999.99999999 (Appendix B, Maximum), and the specification sets 28 digits as a minimum precision, not a maximum. The operand literal 10^27 translates, with a warning that it is above that maximum. See cqframework/cql-tests#145." },
            { "DecimalNeg10Pow28ToZeroOneStepDecimalMinValue", "The expected value -9999999999999999999999999999.99999999 has 36 significant digits, more than a .NET decimal holds exactly, so that literal does not translate; it also lies below the minimum Decimal -99999999999999999999.99999999 (Appendix B, Minimum), and the specification sets 28 digits as a minimum precision, not a maximum. The operand literal 10^27 translates, with a warning that it is above the maximum in magnitude. See cqframework/cql-tests#145." },

            { "ExpandPer0D1", "Throws NotSupportedException: a fractional per over an integer interval would produce Decimal intervals (value-dependent typing). The specification contradicts itself here: the Expand signature yields List<Interval<T>> with T the integer point type, while the section's own example gives Decimal intervals for this expression." },

            { "TestMaxIntervalExceptNull", "Except over two Interval<Any> operands is ambiguous with every typed interval overload (#1627)." },
            { "ExpandListWithNull", "Expand over a List<Any> operand is ambiguous with every typed interval overload (#1627)." },
            { "ExpandEmptyList", "Expand over a List<Any> operand is ambiguous with every typed interval overload (#1627)." },
            { "ExpandNull", "Expand over an Any operand is ambiguous with every typed interval overload (#1627)." },
            { "ExpandPer0D1IntervalOverload", "Throws NotSupportedException: a fractional per over an integer interval would produce Decimal values (value-dependent typing). The Expand signature yields List<T> with T the integer point type; the suite extrapolates the Decimal result from the list overload's example." },

            { "ContainsIsAlsoFalse", "An untyped null list argument does not resolve to the list Contains overload (#2039); Appendix B, List Operators, Contains: the result is false." },
            { "InIsAlsoFalse", "An untyped null list argument does not resolve to the list In overload (#2039); Appendix B, List Operators, In: the result is false." },
        };

        internal static Dictionary<string, string> DoesNotMatchExpectation = new()
        {
            { "ToTime2", "Expects @T14:30:00.000, the SDK gives null. A Time has no timezone offset (Author's Guide: \"Only DateTime values may specify a timezone offset\"), so a string with one is not formatted correctly, and ToTime of such a string is null. cqframework/cql-tests#222 changes the expectation to null." },
            { "ToTime3", "Expects @T14:30:00.000, the SDK gives null. A Time has no timezone offset (Author's Guide: \"Only DateTime values may specify a timezone offset\"), so a string with one is not formatted correctly, and ToTime of such a string is null. cqframework/cql-tests#222 changes the expectation to null." },
            { "ToTime4", "Expects @T14:30:00.000, the SDK gives null. A Time has no timezone offset (Author's Guide: \"Only DateTime values may specify a timezone offset\"), so a string with one is not formatted correctly, and ToTime of such a string is null. cqframework/cql-tests#222 changes the expectation to null." },

            { "DateTimeIncludedInNoMillisecondsTrue", "Expects true, the SDK gives null: a value that ends at seconds and one with milliseconds compare as values of different precision when the seconds agree, where the suite counts the missing milliseconds as 0 (Appendix B, comparison operators: \"seconds and milliseconds are combined as a single precision using a decimal\") (#2356)." },
            { "TimeProperContainsNoMillisecondsFalse", "Expects false, the SDK gives null: a value that ends at seconds and one with milliseconds compare as values of different precision when the seconds agree, where the suite counts the missing milliseconds as 0 (Appendix B, comparison operators: \"seconds and milliseconds are combined as a single precision using a decimal\") (#2356)." },
            { "TimeProperInNoMillisecondsFalse", "Expects false, the SDK gives null: a value that ends at seconds and one with milliseconds compare as values of different precision when the seconds agree, where the suite counts the missing milliseconds as 0 (Appendix B, comparison operators: \"seconds and milliseconds are combined as a single precision using a decimal\") (#2356)." },
            { "DateTimeWithMillisecondsEqualIsFalse", "Expects false, the SDK gives null: a value that ends at seconds and one with milliseconds compare as values of different precision, where the suite counts the missing milliseconds as 0 (Appendix B, comparison operators: \"seconds and milliseconds are combined as a single precision using a decimal\") (#2356)." },
            { "DateTimeWithMillisecondsEqualIsTrue", "Expects true, the SDK gives null: a value that ends at seconds and one with milliseconds compare as values of different precision, where the suite counts the missing milliseconds as 0 (Appendix B, comparison operators: \"seconds and milliseconds are combined as a single precision using a decimal\") (#2356)." },
            { "DateTimeWithMillisecondsGreaterIsFalse", "Expects false, the SDK gives null: a value that ends at seconds and one with milliseconds compare as values of different precision, where the suite counts the missing milliseconds as 0 (Appendix B, comparison operators: \"seconds and milliseconds are combined as a single precision using a decimal\") (#2356)." },
            { "DateTimeWithMillisecondsGreaterIsTrue", "Expects true, the SDK gives null: a value that ends at seconds and one with milliseconds compare as values of different precision, where the suite counts the missing milliseconds as 0 (Appendix B, comparison operators: \"seconds and milliseconds are combined as a single precision using a decimal\") (#2356)." },
            { "DateTimeDurationBetweenMonthUncertain2", "We don't support uncertainty" },
            { "DateTimeDurationBetweenUncertainAdd", "We don't support uncertainty" },
            { "DateTimeDurationBetweenUncertainInterval", "We don't support uncertainty" },
            { "DateTimeDurationBetweenUncertainInterval2", "We don't support uncertainty" },
            { "DateTimeDurationBetweenUncertainMultiply", "We don't support uncertainty" },
            { "DateTimeDurationBetweenUncertainSubtract", "We don't support uncertainty" },
            { "DateTimeDurationBetweenYear", "We don't support uncertainty" },
            { "TimeDurationBetweenHourDiffPrecision2", "We don't support uncertainty" },
            { "DateTimeUncertain", "We don't support uncertainty" },
            { "DecimalMaxValue", "Returns System.Decimal.MaxValue (79228162514264337593543950335) where the suite expects the minimum required maximum 99999999999999999999.99999999; Appendix B, Maximum: implementations that support larger values \"will return the maximum representable decimal for the implementation\"." },
            { "DecimalMinValue", "Returns System.Decimal.MinValue (-79228162514264337593543950335) where the suite expects the minimum required minimum -99999999999999999999.99999999; Appendix B, Minimum: implementations that support larger values \"will return the minimum representable decimal for the implementation\"." },
            { "ReplaceMatchesSpaces", "Returns 'All\\$that...': .NET keeps backslash escapes in the Regex.Replace substitution literally, unlike Java's Matcher." },
            { "SortDatesAsc", "The list mixes DateTimes that are equal up to the coarser precision, whose comparison is null (Appendix B, Less: \"if one input has a value for the precision and the other does not, the comparison stops and the result is null\"); the specification defines no order for such values, so the expected order is one arbitrary choice." },
            { "SortDatesDesc", "The list mixes DateTimes that are equal up to the coarser precision, whose comparison is null (Appendix B, Less: \"if one input has a value for the precision and the other does not, the comparison stops and the result is null\"); the specification defines no order for such values, so the expected order is one arbitrary choice." },



            { "TestQuantityYearEqualA", "A calendar duration compares as equal to the definite-time UCUM unit 'a' or 'mo' instead of yielding null (#1650)." },
            { "TestQuantityYearNotEqualA", "A calendar duration compares as equal to the definite-time UCUM unit 'a' or 'mo' instead of yielding null (#1650)." },
            { "TestQuantityYearsNotEqualA", "A calendar duration compares as equal to the definite-time UCUM unit 'a' or 'mo' instead of yielding null (#1650)." },
            { "TestQuantityMonthEqualMo", "A calendar duration compares as equal to the definite-time UCUM unit 'a' or 'mo' instead of yielding null (#1650)." },
            { "TestQuantityMonthNotEqualMo", "A calendar duration compares as equal to the definite-time UCUM unit 'a' or 'mo' instead of yielding null (#1650)." },
            { "TestQuantityMonthsNotEqualMo", "A calendar duration compares as equal to the definite-time UCUM unit 'a' or 'mo' instead of yielding null (#1650)." },
            { "TestYearEquivalentDays", "1 year ~ 365 days returns false because the comparer converts calendar durations through UCUM, where a year is 365.25 days; Appendix B, Equivalent says calendar-time conversions \"shall be performed according to calendar duration semantics\" (1 year ~ 365 days), while the same section also says implementations \"are not required to support unit conversion\"." },
            { "TestMonthEquivalentDays", "1 month ~ 30 days returns false because the comparer converts calendar durations through UCUM, where a month is 30.4375 days; Appendix B, Equivalent says calendar-time conversions \"shall be performed according to calendar duration semantics\" (1 month ~ 30 days), while the same section also says implementations \"are not required to support unit conversion\"." },

            { "SubstringEmptyAnd0", "Returns null for a startIndex equal to the string's length; the suite expects ''. The specification is ambiguous: Appendix B, Substring leaves \"out of range\" undefined, the Developer's Guide, String Operators says null only when the index is \"greater than the length of the string\", and the suite's own SubstringAB2 expects null for the same situation. See cqframework/cql-tests#149." },
            { "TimeProperContainsPrecisionFalse", "A point at the boundary of an interval wider than the point is properly included, as the specification's point-interval rule requires (\"the interval is not a unit interval containing only the point\"); the suite expects false, see cqframework/cql-tests#152." },
            { "TimeProperInPrecisionFalse", "A point at the boundary of an interval wider than the point is properly included, as the specification's point-interval rule requires (\"the interval is not a unit interval containing only the point\"); the suite expects false, see cqframework/cql-tests#152." },
            { "TestIntersectNull", "The expected result, Interval[5, null), has a null boundary, so comparing it with CQL Equal is null and cannot confirm it; CoreTests.IntervalIntersectNullBoundaryTests checks the boundaries directly." },
        };
    }


}
