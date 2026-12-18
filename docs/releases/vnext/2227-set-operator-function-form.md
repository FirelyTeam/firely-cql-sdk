## Potentially Breaking

- **CQL to ELM translation** — `Union(X, Y)`, `Intersect(X, Y)` and `Except(X, Y)` translate exactly as `X union Y`,
  `X intersect Y` and `X except Y`, as the spec makes the function and the infix spellings of an operator equivalent:
  lists of different element types are cast to a list of a choice, the result of an intersect or except is narrowed,
  and the warnings on an intersect or except of lists without a common type are given. Over lists of unrelated element
  types they used to fail with `Could not resolve call to operator`. A call with a list of a choice on one side used to
  translate by plain overload resolution and now gives the infix result: `Union({2}, {1} union {'a'})` keeps `'a'`
  instead of casting it to `Integer` (giving null), and `Intersect({1} union {'a'}, {2})` is a list of `Integer`
  instead of the choice. The reference translator treats the function form differently from the infix form here. A
  function of the library's own that the call resolves to is still called instead.
  ([#2227](https://github.com/FirelyTeam/firely-cql-sdk/pull/2227),
  [#2191](https://github.com/FirelyTeam/firely-cql-sdk/issues/2191))
