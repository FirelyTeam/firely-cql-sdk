## Fixes

- **CQL to ELM translation** — An `intersect` or `except` of two lists that have no type in common, such as
  `[Encounter] intersect [Observation]` or `{1, 2} except {'a'}`, now gets a warning at the operator: the `intersect`
  is always empty, and the `except` removes nothing from its left operand, apart from null elements, which these
  operators consider equal. No warning is given when an alternative of one operand may hold a value equal to one of the
  other: the same type, a subtype, an implicitly convertible type such as `Integer` and `Decimal`, or another profile
  of the same resource. The ELM is unchanged, and a library with only this warning still translates without errors.
  The Java translator gives no such warning. ([#2166](https://github.com/FirelyTeam/firely-cql-sdk/issues/2166))
