## Potentially Breaking

- **Runtime** — a quantity with the default unit `'1'`, or without a unit, is no longer comparable with a quantity of
  another dimension. It used to be compared by value alone with a quantity of any unit, so `128 '1' < 140 'mm[Hg]'` was
  `true`. Such a comparison (`=`, `!=`, `<`, `<=`, `>`, `>=`) now gives `null`, and `~` gives `false`, as for any two
  quantities of different dimensions. Dimensionless quantities are still compared with each other: `0.5 '1' = 50 '%'`
  is `true`. A quantity without a unit is compared as a quantity with the unit `'1'`.

  This changes CQL evaluation results in two situations. A number compared with a quantity is converted to a quantity
  with the unit `'1'`, so `5 'mg' > 3` gives `null` where it gave `true`. And data that carries a value without a unit
  no longer passes a comparison with a quantity that has one; `FHIRHelpers.ToQuantity` gives a FHIR Quantity without a
  unit the unit `'1'`. The set operators follow: `distinct`, `union`, `intersect` and `except` no longer treat `1 '1'`
  and `1 'cm'` as the same value. The maximum and the minimum Quantity still compare with a quantity of every unit, so
  an interval of quantities with a null boundary behaves as before
  ([#1980](https://github.com/FirelyTeam/firely-cql-sdk/issues/1980)).
