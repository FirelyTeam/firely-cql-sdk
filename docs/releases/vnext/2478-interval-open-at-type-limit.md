## Potentially Breaking

- **Runtime** — an interval selector with an open boundary at the limit of its point type now signals a run-time error,
  a `CqlException<CqlInvalidIntervalError>`, because no point lies beyond that limit: an open low boundary at the
  maximum value (`Interval(2147483647, null]`) or an open high boundary at the minimum value
  (`Interval[null, @0001-01-01)`), for every point type and whatever the other boundary is. Before, a numeric selector
  gave an interval with an unknown boundary, so `2147483647 in Interval(2147483647, null]` was `true`
  ([#2477](https://github.com/FirelyTeam/firely-cql-sdk/issues/2477),
  [#2478](https://github.com/FirelyTeam/firely-cql-sdk/pull/2478)).
  - A date or time of a coarser precision than its type allows, such as `Interval(@9999, null]`, is not an error.
