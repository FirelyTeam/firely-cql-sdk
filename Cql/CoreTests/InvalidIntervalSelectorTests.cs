/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Hl7.Cql.Exceptions;
using Hl7.Cql.Fhir;
using Hl7.Cql.Operators.Errors;
using Hl7.Cql.Primitives;
using Hl7.Cql.Runtime;

namespace CoreTests
{
    /// <summary>
    /// "Note that the ending boundary must be greater than or equal to the starting boundary to construct a valid
    /// interval. Attempting to specify an invalid Interval will result in a run-time error." (CQL 1.5.3 Errata 2,
    /// Author's Guide, Interval Values). These are the selectors the translator does not let CQL text reach:
    /// quantities whose units differ, or that have no value.
    /// </summary>
    [TestClass]
    [TestCategory("UnitTest")]
    public class InvalidIntervalSelectorTests
    {
        private static readonly CqlContext Context = FhirCqlContext.WithDataSource();

        private static CqlQuantity Q(decimal value, string unit) => new(value, unit);

        [TestMethod]
        public void QuantitySelector_LowBeyondHighInAnotherUnit_SignalsAnError()
        {
            var low = Q(2, "g");
            var high = Q(1500, "mg");

            var thrown = Assert.ThrowsException<CqlException<CqlInvalidIntervalError>>(
                () => Context.Operators.Interval(low, high, true, true));

            thrown.Error.Low.Should().BeSameAs(low);
            thrown.Error.High.Should().BeSameAs(high);
        }

        [TestMethod]
        public void QuantitySelector_LowBelowHighInAnotherUnit_GivesTheInterval()
        {
            var low = Q(1500, "mg");
            var high = Q(2, "g");

            var interval = Context.Operators.Interval(low, high, true, true);

            interval!.low.Should().BeSameAs(low);
            interval.high.Should().BeSameAs(high);
        }

        // "Attempting to operate on quantities with invalid units will result in a null." (Appendix B - CQL
        // Reference, section "Quantity"): the order of the boundaries is unknown, so the selector is not known to be
        // invalid.
        [TestMethod]
        [DataRow(true, true)]
        [DataRow(true, false)]
        [DataRow(false, false)]
        public void QuantitySelector_BoundariesOfDifferentDimensions_GivesTheInterval(bool lowClosed, bool highClosed)
        {
            var interval = Context.Operators.Interval(Q(5, "mg"), Q(3, "mm"), lowClosed, highClosed);

            interval.Should().NotBeNull();
        }

        // The boundary is unknown, not the limit of the point type.
        [TestMethod]
        public void QuantitySelector_OpenBoundaryWithoutAValue_GivesTheInterval()
        {
            var unknown = new CqlQuantity(null, "mg");

            Context.Operators.Interval(unknown, null, false, true).Should().NotBeNull();
            Context.Operators.Interval(null, unknown, true, false).Should().NotBeNull();
        }
    }
}
