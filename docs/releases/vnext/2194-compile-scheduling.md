## Performance

- **Code generator** — Compiling the C# of a library set starts each library as soon as the libraries it includes are
  compiled, rather than waiting for a whole level of the dependency graph. Under server GC, which the Packager CLI uses,
  compiling the `dqm-content-qicore-2025` library set takes about 12% less time. The generated C# and assemblies are
  unchanged. ([#2189](https://github.com/FirelyTeam/firely-cql-sdk/issues/2189),
  [#2194](https://github.com/FirelyTeam/firely-cql-sdk/pull/2194))
