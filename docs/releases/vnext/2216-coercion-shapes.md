## Fixes

- **CQL to ELM translation** — An interval selector converted to another point type, such as `Interval[1, 2]` passed
  where an `Interval<Decimal>` is expected, is written as a selector of its converted boundaries,
  `Interval[ToDecimal(1), ToDecimal(2)]`, as the reference translator writes it, instead of reading each boundary and
  its closedness back from a copy of the selector. Each boundary is now evaluated once. An interval that is not a
  selector is still read through its `low`, `high`, `lowClosed` and `highClosed` properties. An argument passed to an
  operand declared `Any`, such as the operand of `IsNull`, `ConvertsToInteger` or `Descendents`, is no longer wrapped
  in an `As` to `System.Any`. Evaluation results do not change.
  ([#2216](https://github.com/FirelyTeam/firely-cql-sdk/issues/2216),
  [#2221](https://github.com/FirelyTeam/firely-cql-sdk/issues/2221))
