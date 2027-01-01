## Potentially Breaking

- **Runtime (`Hl7.Cql.Runtime`, `Hl7.Cql.Fhir`)** — `maximum Decimal` is 99999999999999999999.99999999 and
  `minimum Decimal` is -99999999999999999999.99999999, the values of the CQL Reference (Appendix B, Maximum and
  Minimum). They used to be the limits of the .NET decimal, 79228162514264337593543950335 and its negative.
  `maximum Quantity` and `minimum Quantity` have the same values with the unit `1`. The upstream conformance cases
  `DecimalMaxValue` and `DecimalMinValue` now hold.

  What follows from it:

  - A closed null boundary of a Decimal or Quantity interval stands for these values: `end of Interval[3.0, null]` is
    99999999999999999999.99999999, and `Size` and `width of` count up to it.
  - `successor of` a Decimal or Quantity at or above the maximum is null, and so is `predecessor of` one at or below
    the minimum. Where a value is too large to hold a step of 10^-8, both are null; they used to return their argument.
  - `FhirTypeConverter` writes a closed null boundary of a Decimal or Quantity interval to a FHIR `Range` as the new
    limit, and reads a Quantity bound at that limit back as a closed null.
  - A Quantity with unit `1` and the value 99999999999999999999.99999999 or its negative compares with a quantity of
    any unit, as the maximum and minimum Quantity do.

  A Decimal still holds a value beyond these limits, up to the limits of the .NET decimal: the results of arithmetic
  and the literals that translate do not change. Such a value is greater than `maximum Decimal`, and is still in an
  interval with a closed null high boundary.

  ([#2455](https://github.com/FirelyTeam/firely-cql-sdk/pull/2455),
  [#2451](https://github.com/FirelyTeam/firely-cql-sdk/issues/2451))
