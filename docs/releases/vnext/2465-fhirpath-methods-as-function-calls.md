## Potentially Breaking

- **CQL to ELM translation** — The FHIRPath methods that the specification defines as a System function with the target
  as its first argument now translate, as the call to that function: `X.toString()` is `ToString(X)`, `X.round(Y)` is
  `Round(X, Y)`, and so for `abs`, `allTrue`, `anyTrue`, `ceiling`, the `convertsTo…` methods, `count`,
  `endsWith`, `exp`, `first`, `floor`, `last`, `length`, `ln`, `log`, `lower`, `matches`, `power`,
  `replaceMatches`, `startsWith`, `substring`, `subsumes`, `subsumedBy`, the `to…` conversions, `truncate` and
  `upper`. They were reported as calls that do not resolve. The call is resolved as the function call is, so a function
  of the library itself that applies, such as an own `ToString(x Integer)`, is called before the System function, also
  when it is not `fluent`. A `fluent` function of the method's own name still comes first.
  ([#2465](https://github.com/FirelyTeam/firely-cql-sdk/pull/2465),
  [#2464](https://github.com/FirelyTeam/firely-cql-sdk/issues/2464))
