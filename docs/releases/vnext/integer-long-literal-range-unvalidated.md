## Fixes

- **CQL to ELM translation** — with `ValidateLiterals` off, an Integer or Long literal that does not fit its type, such
  as `9223372036854775808`, `99999999999999999999L` or, while `LongsRequireSuffix` is on, `3000000000`, now gets the
  same located error it gets with `ValidateLiterals` on, instead of translating without a diagnostic, so a library that
  translated without errors can now fail to translate. An unsuffixed number of that kind used to be typed `System.Any`
  in the ELM, which made C# generation throw, and C# generated for such a Long literal evaluated it to null. This
  matches what [#2151](https://github.com/FirelyTeam/firely-cql-sdk/issues/2151) did for Decimal literals.
  `ValidateLiterals` now switches off only the two Decimal and quantity warnings.
  ([#2157](https://github.com/FirelyTeam/firely-cql-sdk/issues/2157))
- **CQL to ELM translation** — an unsuffixed number that does not fit its type now keeps the type Integer, or Long when
  `LongsRequireSuffix` is off, alongside its error, so the expression around it no longer gets an error of its own,
  such as `Could not resolve call to operator Add`. ([#2157](https://github.com/FirelyTeam/firely-cql-sdk/issues/2157))
