## Fixes

- **CQL to ELM translation** — with `ValidateLiterals` off, an Integer or Long literal that does not fit its type, such
  as `9223372036854775808`, `99999999999999999999L` or, while `LongsRequireSuffix` is on, `3000000000`, now gets the
  same located error it gets with `ValidateLiterals` on, instead of translating without a diagnostic, so a library that
  translated without errors can now fail to translate. An unsuffixed number of that kind used to be typed `System.Any`
  in the ELM; it is now left without a type, as with `ValidateLiterals` on. C# generated for such a Long literal
  evaluated it to null. This matches what [#2151](https://github.com/FirelyTeam/firely-cql-sdk/issues/2151) did for
  Decimal literals. `ValidateLiterals` now switches off only the two Decimal and quantity warnings.
  ([#2157](https://github.com/FirelyTeam/firely-cql-sdk/issues/2157))
- **CQL to ELM translation** — negating the minimum Integer or Long again, as in `- -2147483648` or
  `-(-9223372036854775808L)`, now gives a `Negate` of the minimum value, which evaluates to null, instead of a literal
  its type cannot hold. ([#2157](https://github.com/FirelyTeam/firely-cql-sdk/issues/2157))
- **CQL to ELM translation** — with `LongsRequireSuffix` off, `-9223372036854775808` without the L suffix is now the
  minimum Long, instead of an error. ([#2157](https://github.com/FirelyTeam/firely-cql-sdk/issues/2157))
