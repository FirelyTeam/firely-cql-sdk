## Fixes

- **CQL to ELM translation** — an element whose model info gives it a `target` of the form `%value.<path>`, where the
  path is several names with dots between them, is read through that path, as the reference translator reads it. With
  `target="%value.a.b"` on `birth`, `Patient.birth` is now written as one `Property` with the path `a.b` on top of
  `birth`, and for a list element as a query that returns that `Property` of each item. Before, such a target was ignored
  without a message, and the element itself was read. No model info bundled with the SDK has such a target, so only
  libraries that use a model info of their own are affected. Each name holds letters, digits and underscores only: a
  target with an empty name, or with another character in its path, such as `%value.a[k='u']`, is still not interpreted
  ([#407](https://github.com/FirelyTeam/firely-cql-sdk/issues/407)). A path that goes through a list before its last name
  translates, but the ELM-to-C# compiler reports that it cannot bind it.
  ([#2308](https://github.com/FirelyTeam/firely-cql-sdk/issues/2308))
