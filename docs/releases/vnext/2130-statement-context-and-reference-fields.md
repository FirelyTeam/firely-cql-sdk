## Fixes

- **CQL to ELM translation** — a statement takes the context in force where it is written, and a statement before any
  `context` declaration has context `Unfiltered`. Statements used to take the library's last context, or none in a
  library without a context declaration. A library without a namespace no longer has an empty `identifier.system`, the
  implicit `System` using has no version, and a value set reference has `preserve` set to true. This changes the ELM
  the SDK writes for CQL, not the C# generated from it.
  ([#2130](https://github.com/FirelyTeam/firely-cql-sdk/pull/2130))
