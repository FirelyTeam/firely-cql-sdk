## Potentially Breaking

- **Runtime** — `convert` between the default unit `'1'` and another unit no longer copies the value. With a unit of
  another dimension the result is `null`, and `CanConvertQuantity` is `false`: `convert 128 '1' to 'mm[Hg]'` was
  `128 'mm[Hg]'`. With another dimensionless unit the value is converted: `convert 50 '%' to '1'` is `0.5 '1'` where it
  was `50 '1'`, and `convert 0.5 '1' to '%'` is `50 '%'` where it was `0.5 '%'`. A quantity without a unit is converted
  as a quantity with the unit `'1'`, so the same holds for it.

  `convert` now agrees with the comparison of quantities on which units go together:

  - An arbitrary unit such as `'[IU]'` or `'[arb'U]'` converts only to a unit with the same arbitrary unit in it:
    `convert 3 '[IU]' to '1'` is `null` where it was `3 '1'`, and `convert 1 '[IU]/mL' to '[IU]/L'` stays `1000 '[IU]/L'`.
  - A unit written as a slash and annotations only, such as `'/{hpf}'`, converts as the unit `'1'`.
  - A unit of the same size as `'1'`, such as `'mol/mol'`, keeps the value exactly.
  - A conversion whose result does not fit a Decimal gives `null`: to a power of ten such as `'10*-29'` and from it,
    where a value that is not zero would come out as zero.

  This changes CQL evaluation results wherever a quantity with the unit `'1'`, or without a unit, is converted to
  another unit, or a quantity is converted to `'1'`. `FHIRHelpers.ToQuantity` gives a FHIR Quantity without a unit the
  unit `'1'` ([#2352](https://github.com/FirelyTeam/firely-cql-sdk/issues/2352)).
