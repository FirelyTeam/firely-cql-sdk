## Potentially Breaking

- **CQL to ELM translation** — Unary `+` and `-` check their operand type: only Integer, Long, Decimal and Quantity
  are accepted, and any other type is a semantic error. `-'me'` was the String `'-me'`, `-@2014-01-01` translated to
  a `Negate` over a Date, and `+'me'`, `+true` and `+@2014-01-01` gave their operand. Unary minus now resolves like
  any other call: `-null` and `-{ 1, 2 }` are errors because the call is ambiguous, as `Abs(null)` is (write
  `-(null as Integer)`), and a choice operand is cast to the type of the chosen overload, so a value of another type
  in the choice gives `null`. A valid `+x` still translates to `x`. Because CQL that translated before is now
  rejected, this forces at least a MESO version bump ([docs/versioning.md](../../versioning.md))
  ([#2461](https://github.com/FirelyTeam/firely-cql-sdk/issues/2461),
  [#2261](https://github.com/FirelyTeam/firely-cql-sdk/issues/2261),
  [#2463](https://github.com/FirelyTeam/firely-cql-sdk/pull/2463)).

## Fixes

- **CQL to ELM translation** — Unary minus on a FHIR `integer`, `decimal` or `Quantity` converts the operand to its
  System type first. It gave C# that did not compile, a cast exception at run time, or a FHIR `Quantity` as result
  ([#2463](https://github.com/FirelyTeam/firely-cql-sdk/pull/2463)).
