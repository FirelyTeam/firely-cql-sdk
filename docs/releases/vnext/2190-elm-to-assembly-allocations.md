## Performance

- **Code generator** — Converting ELM to .NET assemblies allocates about half as much. Preprocessing the ELM no longer
  builds its debug text when debug logging is off, and its tree walker no longer allocates at every node: preprocessing
  the `dqm-content-qicore-2025` library set allocates 33 MB instead of 1,247 MB, and preprocessing with building the
  definitions takes about half the time. Compiling the C# reads each library's assembly once instead of once for every
  library that includes it. The generated C# and assemblies are unchanged.
  ([#2189](https://github.com/FirelyTeam/firely-cql-sdk/issues/2189),
  [#2190](https://github.com/FirelyTeam/firely-cql-sdk/pull/2190))
- **Packager CLI** — The CLI runs with server GC. Packaging the `dqm-content-qicore-2025` library set takes about 13%
  less time, with about the same peak memory; on a machine with many cores, server GC may reserve more memory per
  process. ([#2189](https://github.com/FirelyTeam/firely-cql-sdk/issues/2189),
  [#2190](https://github.com/FirelyTeam/firely-cql-sdk/pull/2190))
