## Potentially Breaking

- **Runtime (`Hl7.Cql.Fhir`)** — `FhirTypeConverter` keeps the difference between a closed and an open null interval
  boundary when it writes a CQL interval to a FHIR `Range` or `Period` and when it reads one back. It follows
  "Interval Boundaries" in the
  [continuous build of Using CQL with FHIR](https://github.com/HL7/cql-ig/blob/e9622bc8574fe8eeec7eceeb94f2231802cf055c/input/pages/conformance.md#interval-boundaries);
  the published versions and the 3.0.0 ballot do not have that section. The signatures do not change, the converted
  values do.

  Writing:

  | CQL boundary | FHIR value | Before |
  |---|---|---|
  | Closed null, in a `Range` | The minimum or maximum of the point type: `Interval[5, null]` of Integer has a `high` of 2147483647 | No bound |
  | Closed null low, in a `Period` | A `start` at the minimum: `0001-01-01`, or `0001-01-01T00:00:00.000Z` for DateTime and Time | No `start` |
  | Open null high, in a `Period` | An `end` without a value that has a `data-absent-reason` of `unknown` | No `end` |
  | Open with a value, of Quantity | One step inward: `Interval[1 'mg', 4 'mg')` has a `high` of 3.99999999 `mg` | The value itself, 4 `mg` |

  - An open null bound of a `Range`, an open null `start` and a closed null `end` of a `Period` are still left out.
  - The limits of Decimal and Quantity are the SDK's own, -79228162514264337593543950335 and
    79228162514264337593543950335. The limit of a Quantity has the unit of the other boundary, or `1` when there is none.
  - An empty or crossing interval is still written without an error.

  Reading:

  | FHIR value | CQL boundary | Before |
  |---|---|---|
  | `Range` without `low` or `high`, or with one that has no value | Open null: unknown | Closed null: the minimum or maximum |
  | `Period` without a `start` | Open null: unknown | Closed null: the minimum |
  | `Period` with an `end` that has an extension and no value | Open null: unknown | Closed null: the maximum |

  A bound that is present is still a closed boundary with that value, also when the value is the minimum or maximum of
  the point type. A `Period` without an `end` still runs to the maximum.

  This changes results for a host that converts a FHIR `Range` or `Period` with `FhirTypeConverter`, with
  `ConvertRangeToCqlInterval` or `ConvertPeriodToCqlInterval`, or with `ICqlOperators.Convert`, and passes the interval
  to CQL, for example as a parameter. An operator over an interval with an unknown boundary gives `null` where the answer
  depends on that boundary: for a `Range` with only a `low` of 5, `10 in` the interval was `true` and is now `null`. To
  keep an unbounded side, give the `Range` or the `Period.start` the minimum or maximum value. A `Period` or `Range` that
  CQL converts with `FHIRHelpers.ToInterval` does not use these conversions and is not affected.

  A closed null Quantity boundary is read back as the maximum or minimum in its unit. Compared with a quantity in a
  smaller unit, that value can be too large to convert, and the comparison gives `null`: `7000 'g' in Interval[5 'kg', null]`
  is `true`, and `null` after the interval has been written to a `Range` and read back.

  Also new:
  - A `Period` converts to an `Interval<Time>`, which takes the time of day of each boundary. `ConvertPeriodToCqlInterval`
    gives one for the type name `Interval<Time>`, which it used to read as `Interval<DateTime>`.
  - `ConvertPeriodToCqlInterval` and `ConvertRangeToCqlInterval` accept the qualified type names that the
    `cqf-cqlType` extension has, such as `Interval<System.Date>` and `Interval<System.Integer>`. They used to read
    those as `Interval<DateTime>` and `Interval<Quantity>`.

  ([#PRNUM](https://github.com/FirelyTeam/firely-cql-sdk/pull/PRNUM),
  [#2358](https://github.com/FirelyTeam/firely-cql-sdk/issues/2358))
