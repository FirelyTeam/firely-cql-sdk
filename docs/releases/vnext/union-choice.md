## Fixes

- **CQL to ELM translation** — the infix operators `union` (and `|`), `intersect` and `except` translate over lists of
  different element types, as the Choice Types section of the developer's guide allows, instead of failing with
  `Could not resolve call to operator Union`. As the reference translator does, both operands are cast to a list of the
  choice of their element types, flattened and without duplicates, so `[Condition] union [Procedure]` is a
  `List<Choice<FHIR.Condition, FHIR.Procedure>>` and a union of two profiles of one resource, such as two QICore
  `Condition` profiles, translates. A union keeps that choice. The result of an `except` is narrowed to the element
  type of its left operand, and the result of an `intersect` to the alternatives both operands have, as the spec gives
  them; the reference translator types both as the choice. An `intersect` keeps the choice when an alternative of one
  operand may hold values equal to those of another alternative of the other: a subtype, an implicitly convertible
  type, or another profile of the same resource. Lists whose element types convert implicitly, such as `{1} union {2.0}`, are converted as
  before. ([#1295](https://github.com/FirelyTeam/firely-cql-sdk/issues/1295))
