## Potentially Breaking

- **Runtime** — Comparing two quantities in different units of the same dimension now asks the metric service
  (`IMetricService.TryCompare`) for their order. The comparison used to convert both to UCUM base units and compare
  the results as decimals, which reads 8 decimals, so two quantities that are small in base units compared as equal.
  This changes CQL evaluation results: `0.25 'mg/d' > 125 'ug/d'`, `5 'uL' > 0.002 'mL'` and `1 'ng' < 2000 'pg'` are
  now `true` (they were `false`), and `0.25 'mg/d' = 125 'ug/d'` is now `false` (it was `true`). The same holds for a
  quotient of two quantities, which is in base units: `(1.25 'mg' / 5 'd') > 0.125 'mg/d'` is now `true`.

  Operators that compare quantities through the same rules change with them: `in`, `contains`, `distinct`, `union`,
  `intersect`, `except`, `IndexOf`, sorting, and interval operators over quantity boundaries. Quantities with the same
  unit text, equivalence (`~`), calendar years and months, and arbitrary units are unchanged. A host that passes its
  own `IMetricService` now has its `TryCompare` called. Because CQL evaluation results change, this forces at least a
  MESO version bump ([versioning](../../versioning.md)).
  ([#2405](https://github.com/FirelyTeam/firely-cql-sdk/pull/2405),
  [#1984](https://github.com/FirelyTeam/firely-cql-sdk/issues/1984))
