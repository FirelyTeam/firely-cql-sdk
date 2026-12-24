## Potentially Breaking

- **CQL to ELM translation** — The FHIRPath method `descendants`, also spelled `descendents`, has the result type
  `List<Any>`, as the specification declares it, and no longer `Any`. A call to it can be used directly where a list is
  expected. As an operand where a single value is expected, such as in `Upper(X.descendants())`, the list is converted
  with `singleton from`, unless list demotion is disabled. A cast to a type that a list cannot be, such as
  `X.descendants() as Integer`, is now an error: write `(singleton from (X.descendants())) as Integer`.
  ([#2339](https://github.com/FirelyTeam/firely-cql-sdk/issues/2339))

## Fixes

- **CQL to ELM translation** — A call to a System function that does not translate has one error. A call whose arguments
  the function does not take, such as `'a'.Truncate()`, `1.AgeInYears()` or `descendants(1, 2)`, is reported as one that
  does not resolve, under the name the author wrote, and no longer also as one in the wrong syntax or as one without a
  `Patient`. Beside a function of the library itself that does not apply, `Start` of a choice again says which types it
  is ambiguous between, and `AgeInHoursAt`, `AgeInMinutesAt` and `AgeInSecondsAt` again resolve.
  ([#2339](https://github.com/FirelyTeam/firely-cql-sdk/issues/2339))
- **CQL to ELM translation** — Clearer messages: the error of a call in method syntax to a System operator that is not
  `fluent`, and the warning that a function hides a System operator, no longer list optional operands that the call does not
  have; the error of a reference to a private definition always names the library, not the alias it is included under;
  and the error of an ambiguous call lists no private functions of an included library, and lists the others in an
  order that does not depend on the order of their definitions.
  ([#2339](https://github.com/FirelyTeam/firely-cql-sdk/issues/2339))
