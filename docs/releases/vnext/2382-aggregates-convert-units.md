## Potentially Breaking

- **Runtime** — The Quantity aggregates `Sum`, `Avg`, `Median`, `StdDev`, `Variance`, `PopulationStdDev` and
  `PopulationVariance` convert their elements to one unit instead of comparing the unit texts. This changes CQL
  evaluation results:
  - **Elements in convertible units give a value where they gave null with a warning.** `Sum({ 1 'cm', 1 'm' })` is
    `101 'cm'`, `Avg({ 2 'h', 30 'min' })` is `75 'min'` and `Median({ 1 'mg', 2 'g', 3 'mg' })` is `3 'mg'`. The
    result is in the most granular unit among the elements, as for `+`, so it does not depend on the order of the
    elements; of two units of the same size the first is used.
  - **A CQL calendar duration keyword counts as its UCUM unit**, as it does when quantities are compared:
    `Sum({ 2 hours, 30 'min' })` is `150 'min'` and `Sum({ 1 day, 1 week })` is `8 day`.
  - **`PopulationStdDev` and `PopulationVariance` no longer ignore units.** They used to compute over the bare
    numbers of any mix of units; they now convert like the others, and give null with a warning for units that
    cannot be converted.
  - **`StdDev` and `Variance` no longer treat units that differ only in case as the same unit.**

  The aggregates accept the units that `convert` converts: `Sum({ 1 '1', 50 '%' })` is `150 '%'`. The result is still
  null, with one warning, when the units have different dimensions or one is not a UCUM unit.
  Elements whose units are written the same way are aggregated as before. `Product`, `Max` and `Min` are unchanged.
  Generated C# does not change. Because CQL evaluation results change, this forces at least a MESO version bump
  ([versioning](../../versioning.md)).
  ([#2382](https://github.com/FirelyTeam/firely-cql-sdk/pull/2382),
  [#1962](https://github.com/FirelyTeam/firely-cql-sdk/issues/1962))
