## Potentially Breaking

- **Runtime** — `ICqlOperators` has a new member, `Collapse(IEnumerable<CqlInterval<object?>?>?, string?)`, for a
  list of intervals of `Any`. A class of your own that implements `ICqlOperators` has to add it. Generated C# that
  calls it needs this runtime. `GeneratorToolVersion` is now 7.1.0.0
  ([#2459](https://github.com/FirelyTeam/firely-cql-sdk/pull/2459)).

## Fixes

- **CQL to ELM translation and runtime** — `collapse` over a list of intervals without a point type, such as
  `collapse { Interval(null, null) }`, now translates and evaluates, also from ELM of the reference translator. The
  translator reported the call as ambiguous between the typed `Collapse` overloads. The result keeps the single
  interval, as the specification says: "If the list of intervals contains a single interval, the result is a list
  with that interval." Null elements are left out, and several such intervals are merged only where it is certain
  that they overlap: `Interval[null, null]` covers every other interval. The C# generated for libraries that
  compiled before does not change
  ([#2459](https://github.com/FirelyTeam/firely-cql-sdk/pull/2459),
  [#1627](https://github.com/FirelyTeam/firely-cql-sdk/issues/1627)).
