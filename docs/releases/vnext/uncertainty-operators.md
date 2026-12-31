## Potentially Breaking

- **Runtime and code generation** — `ICqlOperators` gains members for an uncertainty, the range of values that a
  duration or a difference between imprecise dates and times can have, as the new `CqlUncertain<int>`
  (`Hl7.Cql.Primitives`). `Abs`, `Add`, `In` (an interval), `Modulo`, `Multiply`, `Negate`, `Subtract`, `Sum` and
  `TruncatedDivide` have a new overload. `CertainValue` gives the value of an uncertainty that stands for one value,
  and `CertainValues` those of a list of them. `UncertainToAny` and `AnyToUncertain` turn an uncertainty into a value
  of any type and back. `Equal`, `Equivalent`, `Less`, `LessOrEqual`, `Greater`, `GreaterOrEqual`, `Min` and `Max`
  also take uncertainties, without a new overload.
  - **Who sees a difference:** only code that implements `ICqlOperators` itself. The new members have no default
    implementation, so such code does not compile until it has all of them.

  No operator returns an uncertainty for operands that are none, so generated C# and CQL evaluation results do not change.
  ([#132](https://github.com/FirelyTeam/firely-cql-sdk/issues/132))
