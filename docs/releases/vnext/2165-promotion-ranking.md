## Potentially Breaking

- **CQL to ELM translation** — overloads that a list or interval promotion or demotion reaches now rank by the
  conversion the element or point needs, which is added to the cost of the promotion or demotion, as the reference
  translator scores them. `Sum(5)` translates to `Sum(ToList(5))` over a `List<Integer>` instead of failing as
  ambiguous between `Sum(List<Integer>)`, `Sum(List<Long>)`, `Sum(List<Decimal>)` and `Sum(List<Quantity>)`; the same
  holds for `Max(5)`, `Product(5)` and `Abs({ 1 })`, and `Avg(5)` takes `List<Decimal>`. A function overloaded on
  `Integer` and `Decimal` called with `{ 5 }` demotes to the `Integer` overload. The same ranking applies to interval
  promotion and demotion when they are enabled. Some calls that resolved before change: one whose arguments needed
  such a promotion or demotion can now resolve to another overload, or be reported as ambiguous where the
  reference translator's scoring ties too; and the result type of a call can change, as `Coalesce(5, { 1.0 })` is now a `Decimal`
  instead of a `List<Decimal>`.
- **CQL to ELM translation** — the element or point of a promotion or demotion that needs an implicit conversion is
  now converted, where it was cast with `As` or only retyped: `ToList(ToDecimal(5))` instead of
  `ToList(As(5, Decimal))`, `ToDecimal(SingletonFrom({ 5 }))`, and `FHIRHelpers.ToString(SingletonFrom(...))` for a
  list of `FHIR.string` passed as a `String`. This changes the ELM, and can change the results of evaluating it.
  ([#1981](https://github.com/FirelyTeam/firely-cql-sdk/issues/1981))

## Fixes

- **CQL to ELM translation** — the function form `Collapse(X)`, without a `per` quantity, translates like
  `collapse X` instead of failing with an exception, and `Collapse` of a single interval promotes it to a list.
  ([#1981](https://github.com/FirelyTeam/firely-cql-sdk/issues/1981))
