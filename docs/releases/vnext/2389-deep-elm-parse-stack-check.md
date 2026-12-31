## Fixes

- **Runtime (`Hl7.Cql.Elm`)** — `Library.ParseFromJson` and `Library.LoadFromJson` no longer end the process with a
  stack overflow while writing the parsed tree back to UTF-8 for ELM nested too deeply for the stack. The reader's other
  walks checked the stack and threw a `JsonException`, but this one did not, and depending on frame sizes, for example
  with a profiler attached, it could overflow first. It now checks the stack at every level as well.
  ([#2389](https://github.com/FirelyTeam/firely-cql-sdk/pull/2389),
  [#2296](https://github.com/FirelyTeam/firely-cql-sdk/issues/2296))
