## Fixes

- **CQL to ELM translation** — an element of the value being sorted, named in a `sort by` item, is written as the
  reference translator writes it. A bare name, such as `sort by id`, is a `ByColumn` with the name as its `path`, where
  it was a `ByExpression` over a `Property` of `$this`. A name inside a larger expression, such as `a` in
  `sort by a.F()` or `sort by Abs(a)`, is an `IdentifierRef`, which the ELM specification defines for an attribute in
  an iteration scope such as a sort. With a model that maps the element onto the value of a FHIR primitive (the
  `target` `%value.value`, as `Encounter.status` has in QICore), the item stays a `ByExpression` that reads the `value`
  of an `IdentifierRef` naming the element. The sort order is unchanged.
  ([#2215](https://github.com/FirelyTeam/firely-cql-sdk/issues/2215))
