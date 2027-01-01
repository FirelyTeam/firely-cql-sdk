## Potentially Breaking

- **CQL to ELM translation** — `ToDecimal` now takes an Integer or a Long, so `ToDecimal(5)` is `5.0` and
  `ToDecimal(5L)` is `5.0`. The call did not resolve before, and the generated C# did not compile. A call whose
  argument is a choice that holds more than one of Boolean, Integer, Long and String, such as
  `ToDecimal(if X then 5 else '7.5')`, is now reported as ambiguous, as the same call to `ToLong` is. It resolved
  to the Boolean or the String overload before and gave `null` when the value was an Integer. Convert such an
  argument with `as` first. Regenerate ELM; `GeneratorToolVersion` does not change
  ([#2456](https://github.com/FirelyTeam/firely-cql-sdk/pull/2456),
  [#2424](https://github.com/FirelyTeam/firely-cql-sdk/issues/2424)).
