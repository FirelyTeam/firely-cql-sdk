## Potentially Breaking

- **Runtime** — `convert` between the default unit `'1'` and another unit no longer copies the value. With a unit of
  another dimension the result is `null`, and `CanConvertQuantity` is `false`: `convert 128 '1' to 'mm[Hg]'` was
  `128 'mm[Hg]'`. With another dimensionless unit the value is converted: `convert 50 '%' to '1'` is `0.5 '1'` where it
  was `50 '1'`, and `convert 0.5 '1' to '%'` is `50 '%'` where it was `0.5 '%'`. A quantity without a unit is converted
  as a quantity with the unit `'1'`, so the same holds for it.

  Two conversions the metric service does not offer give `null` where the value used to be copied: one between `'1'`
  and a unit written with a leading slash and an annotation, such as `'/{hpf}'`, and one to a power of ten too small
  for a Decimal, such as `'10*-29'`. An arbitrary unit such as `'[IU]'` is still converted to and from `'1'` with
  the same value, because the metric service treats it as dimensionless.

  This changes CQL evaluation results wherever a quantity with the unit `'1'`, or without a unit, is converted to
  another unit, or a quantity is converted to `'1'`. `FHIRHelpers.ToQuantity` gives a FHIR Quantity without a unit the
  unit `'1'` ([#2352](https://github.com/FirelyTeam/firely-cql-sdk/issues/2352)).
