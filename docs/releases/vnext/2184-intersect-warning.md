## Fixes

- **CQL to ELM translation** — An `intersect` or `except` of two lists that have no type in common, such as
  `[Encounter] intersect [Observation]` or `{1, 2} except {'a'}`, now gets a warning at the operator: the `intersect`
  is always empty, and the `except` removes nothing from its left operand, apart from null elements, which these
  operators consider equal. No warning is given when an alternative of one operand may hold a value equal to one of the
  other: the same type, a subtype, an implicitly convertible type such as `Integer` and `Decimal`, another profile of
  the same resource, or a list whose elements may equal those of the other list. The ELM is unchanged, and a library
  with only this warning still translates without errors. The Java translator gives no such warning. The FHIRPath
  methods `.intersect()` and `.exclude()` get the same warning.
  ([#2166](https://github.com/FirelyTeam/firely-cql-sdk/issues/2166))
- **CQL to ELM translation** — An `intersect` of lists of choices whose alternatives include lists that may hold equal
  values, such as a `List<Integer>` and a `List<Choice<Integer, String>>`, keeps the choice as its result type instead
  of narrowing it to the alternatives both operands have, so such lists are no longer cast to another alternative. This
  can change the evaluation result of such an expression. ([#2166](https://github.com/FirelyTeam/firely-cql-sdk/issues/2166))
