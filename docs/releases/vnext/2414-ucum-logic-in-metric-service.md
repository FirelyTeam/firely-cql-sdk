## Potentially Breaking

- **Runtime** — All comparison, conversion and arithmetic of quantity units is done by the `IMetricService` of
  `Fhir.Metrics` 2.0.0, a new major version of that dependency. The SDK no longer has conversion tables or unit rules of
  its own; it adds only the CQL calendar durations and the default unit `'1'`. This changes CQL evaluation results:

  - **`*`, `/` and `div` answer in the units of the operands**, by the rules of HL7 FHIR-60557, instead of in base units:

    | Expression | Result | Before |
    |---|---|---|
    | `1.0 'cm' * 2.0 'cm'` | `2.00 'cm2'` | `0.0002000000 'm2'` |
    | `100 'mL/h' * 30 'min'` | `50 'mL'` | `0.00005 'm3'`, with a rounding difference |
    | `90 'mg/dL' / 5 'mmol/L'` | `180 'mg/mmol'` | `0.0000000000000000000002988972 'g'` |
    | `350 'mg' / 70 'kg'` | `5 'mg/kg'` | `0.000005` with an empty unit |
    | `2 'kg' / 1 'g'` | `2 'kg/g'`, which equals `2000 '1'` | `2000` with an empty unit |
    | `5 'g' div 2 'kg'` | `0 '1'` | `0` with an empty unit |

    Logic that reads the `value` of a product or a quotient on its own has to convert it to the expected unit first.
    `div` truncates in the new unit, so its amount can change too: `7 'cm2' div 2 'cm'` is `3 'cm'` where it was
    `0 'm'`. A product or a quotient with a unit such as `'Cel'` or `'[pH]'` gives a value where it gave `null`: `37 'Cel' / 2 'h'` is `18.5 'Cel/h'`.
  - **A unit that is not valid UCUM gives `null`**, also when both quantities have the same unit: `1 'foo' + 1 'foo'` was
    `2 'foo'` and `1 'foo' = 1 'foo'` was `true`. This includes common spellings such as `'mmHg'` and an empty unit. `~`
    still gives `true` for the same value and unit text. `Sum`, `Avg`, `Product` and the other aggregates give `null`
    with a warning, as `+` does: `Sum({ 1 'tablets', 2 'tablets' })` was `3 'tablets'`. The CQL Reference requires this
    for the comparison operators, `=`, `+` and `-`: "Attempting to operate on quantities with invalid units will
    result in a null."
  - **Arbitrary units do not mix in arithmetic.** `1 '[IU]' + 1 '[arb'U]'` and `1 '[IU]' + 1` are `null` where they gave a
    value ([#2384](https://github.com/FirelyTeam/firely-cql-sdk/issues/2384)).
  - **Quantities in different units are compared by their exact amounts.** They used to be compared to 8 decimal places
    in base units, where a difference between small amounts was lost: `1 'a' = 12 'mo'` is `true` where it was `false`,
    and `0.25 'mg/d' > 125 'ug/d'` is `true` where it was `false`. Quantities in the same unit compare as Decimals do,
    on 8 decimal places, as before: `10.0 'm' / 3 = 3.33333333 'm'` is `true`. A converted value is compared exactly
    with a quantity in another unit: `(convert 5.5 'cm' to '[in_i]') = 5.5 'cm'` is `false` where it was `true`, because
    the converted value is cut off at the digits a Decimal holds. Use `~` for these.
  - **Dimensionless units convert in arithmetic**: `0.5 + 50 '%'` is `100.0 '%'` where it was `null`. A quantity
    without a unit calculates as one with the unit `'1'`, and an annotation such as `'{count}'` converts to and from `'%'`.
  - **`convert` is exact and gives no trailing zeros**: `convert 1 'd' to 'wk'` and back is `1 'd'`.
  - **A calendar duration divides by the same duration in singular or plural**: `10 days / 2 day` is `5 '1'` where it was
    `null`. `convert 1 second to 'S'` is `null` where it was `1 'S'`: UCUM units are case-sensitive.
  - **Calendar durations of weeks and below convert among each other**: `convert 1 week to days` is `7 days` and
    `convert 1 day to hours` is `24 hours`, where both were `null`.

  A service in `FhirCqlContextOptions.MetricService` now answers for every pair of quantities, also in the same unit. It must
  implement the members that `Fhir.Metrics` 2.0.0 adds to `IMetricService`, and has to calculate exactly: a service that
  rounds to significant digits changes the result of every quantity operation.

  Generated C# does not change. Because CQL evaluation results change and `Fhir.Metrics` crosses a major version, this
  forces at least a MESO version bump ([versioning](../../versioning.md)).
  ([#2414](https://github.com/FirelyTeam/firely-cql-sdk/pull/2414),
  [#2271](https://github.com/FirelyTeam/firely-cql-sdk/issues/2271))
