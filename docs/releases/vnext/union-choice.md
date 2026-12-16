## Fixes

- **CQL to ELM translation** — `union`, `intersect` and `except` translate over lists of different element types, as
  the Choice Types section of the developer's guide allows, instead of failing with `Could not resolve call to operator
  Union`. As the reference translator does, both operands are cast to a list of the choice of their element types,
  flattened and without duplicates, so `[Condition] union [Procedure]` is a `List<Choice<FHIR.Condition, FHIR.Procedure>>`
  and a union of two profiles of one resource, such as two QICore `Condition` profiles, translates. A union keeps that
  choice; the result of an `intersect` is narrowed to the alternatives both operands have, and of an `except` to the
  element type of its left operand. Lists whose element types convert implicitly, such as `{1} union {2.0}`, are
  converted as before. ([#1295](https://github.com/FirelyTeam/firely-cql-sdk/issues/1295))
