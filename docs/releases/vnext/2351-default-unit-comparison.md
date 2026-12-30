## Potentially Breaking

- **Runtime** — a quantity with the default unit `'1'`, or without a unit, is compared by dimension, like every other
  quantity. It used to be compared by value alone with a quantity of any unit, so `128 '1' < 140 'mm[Hg]'` was `true`
  and `0.5 '1' = 50 '%'` was `false`. A quantity without a unit is compared as a quantity with the unit `'1'`.

  This changes CQL evaluation results:

  - With a quantity of another dimension, `=`, `!=`, `<`, `<=`, `>` and `>=` give `null` and `~` gives `false`:
    `128 '1' < 140 'mm[Hg]'` is `null`.
  - With another dimensionless quantity the units are converted: `0.5 '1' = 50 '%'` is `true`, and
    `1 '1' = 1000000 '[ppm]'` is `true`.
  - A number compared with a quantity is converted to a quantity with the unit `'1'`, so both points apply to it:
    `5 'mg' > 3` is `null` where it was `true`, and `9.5 '%' > 9` is `false` where it was `true`, since 9.5 % is 0.095.
  - Data that carries a value without a unit no longer passes a comparison with a quantity of another dimension;
    `FHIRHelpers.ToQuantity` gives a FHIR Quantity without a unit the unit `'1'`.
  - A number compared with a quantity whose unit has no conversion to a canonical unit gives `null` where it gave
    `true`: `37 'Cel' > 36` and `7.4 '[pH]' > 7`. The same goes for a calendar duration: `5 days > 3` is `null`.
  - `in`, `contains`, `IndexOf`, `includes`, and `=` and `~` of lists no longer treat `1 '1'` and `1 'cm'` as the same
    value. Neither does `distinct` over ratios: `1:2` and `1 'cm':2 'cm'` are kept apart.
  - Units that differ only in an annotation or a unity are now compared: `3 '{cells}/uL' = 3 '/uL'` is `true` where it
    was `null`.

  - A quantity in an arbitrary unit, such as `'[IU]'` or `'[arb'U]'`, is compared only with a quantity whose unit has
    the same arbitrary unit in it: `1 '[IU]' = 1 '1'` and `1 '[IU]' = 1 '[arb'U]'` are `null` where they were `true`,
    and `1 '[IU]/mL' = 1000 '[IU]/L'` stays `true`. UCUM defines an arbitrary unit as commensurable with no other unit.
    Quantity arithmetic is unchanged and still combines arbitrary units: `1 '[IU]' + 1 '[arb'U]'` is `2 '[IU]'`
    ([#2384](https://github.com/FirelyTeam/firely-cql-sdk/issues/2384)).
  - Equal quantities of dimensionless units are one value for `distinct`, `union` and `except`:
    `distinct { 1 '1', 1 'mol/mol' }` has one element where it had two.

  The maximum and the minimum Quantity still compare with a quantity of every unit, so an interval of quantities with
  a null boundary behaves as before ([#1980](https://github.com/FirelyTeam/firely-cql-sdk/issues/1980)).
