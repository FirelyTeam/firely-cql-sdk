## Fixes

- **Runtime (`Hl7.Cql.Elm`)** — `Library.ParseFromJson` and the other ELM JSON readers throw a `JsonException` for
  ELM nested too deeply for the stack in every case, instead of sometimes ending the process with a stack overflow.
  After its own checked walks, the reader wrote the parsed tree back to UTF-8 through a walk that did not check the
  stack; depending on frame sizes, for example with a profiler attached, that walk could overflow first. It now checks
  the stack at every level as well.
  ([#2389](https://github.com/FirelyTeam/firely-cql-sdk/pull/2389),
  [#2296](https://github.com/FirelyTeam/firely-cql-sdk/issues/2296))
