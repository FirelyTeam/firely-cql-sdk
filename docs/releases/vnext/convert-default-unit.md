## Potentially Breaking

- **Runtime** — `convert` between the default unit `'1'` and another unit no longer copies the value. With a unit of
  another dimension the result is `null`, and `CanConvertQuantity` is `false`: `convert 128 '1' to 'mm[Hg]'` was
  `128 'mm[Hg]'`. With another dimensionless unit the value is converted: `convert 50 '%' to '1'` is `0.5 '1'` where it
  was `50 '1'`, and `convert 0.5 '1' to '%'` is `50 '%'` where it was `0.5 '%'`. A quantity without a unit is converted
  as a quantity with the unit `'1'`, so the same holds for it.

  This changes CQL evaluation results wherever a quantity with the unit `'1'`, or without a unit, is converted to
  another unit, or a quantity is converted to `'1'`. `FHIRHelpers.ToQuantity` gives a FHIR Quantity without a unit the
  unit `'1'` ([#2352](https://github.com/FirelyTeam/firely-cql-sdk/issues/2352)).
