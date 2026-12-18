## Performance

- **Code generator** — Compiling the C# of a library set starts each library as soon as the libraries it includes are
  compiled, rather than waiting for a whole level of the dependency graph, and starts the library with the longest chain
  of dependents first. Compiling the `dqm-content-qicore-2025` library set takes 7–9% less time. The generated C# and
  assemblies are unchanged. ([#2189](https://github.com/FirelyTeam/firely-cql-sdk/issues/2189),
  [#2194](https://github.com/FirelyTeam/firely-cql-sdk/pull/2194))
