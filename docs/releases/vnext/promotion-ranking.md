## Fixes

- **CQL to ELM translation** — overloads that a list or interval promotion or demotion reaches now rank by the
  conversion the element or point needs, as the reference translator scores them. `Sum(5)` translates to
  `Sum(ToList(5))` with signature `List<Integer>` instead of failing as ambiguous between `Sum(List<Integer>)`,
  `Sum(List<Long>)`, `Sum(List<Decimal>)` and `Sum(List<Quantity>)`; likewise a function overloaded on `Integer` and
  `Decimal` called with `{ 5 }` demotes to the `Integer` overload. The same ranking applies to interval promotion and
  demotion when they are enabled. A call that resolved before can resolve to a different overload when one of its
  arguments is promoted or demoted with an element conversion and another overload needs cheaper conversions overall.
  ([#1981](https://github.com/FirelyTeam/firely-cql-sdk/issues/1981))
