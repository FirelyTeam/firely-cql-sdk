## Fixes

- **CQL to ELM translation and code generator** — `collapse null` now translates and evaluates to `null`. The
  translator reported the call as ambiguous between the typed `Collapse` overloads. It now writes the source as a
  null cast to a list of intervals of `Any`, as the reference translator does, and the compiler gives `null` for a
  `Collapse` over that source, also in ELM of the reference translator. A `Collapse` over another list of intervals
  of `Any`, such as `collapse { Interval(null, null) }`, is still not translated. The C# generated for libraries
  that compiled before does not change. `GeneratorToolVersion` is now 6.6.5.0
  ([#2398](https://github.com/FirelyTeam/firely-cql-sdk/pull/2398),
  [#1627](https://github.com/FirelyTeam/firely-cql-sdk/issues/1627)).
