## Fixes

- **CQL to ELM translation** — with `ValidateLiterals` off, a Decimal literal that a .NET decimal cannot hold exactly,
  such as `123456789012345678901234567890.0`, now gets the same located error it gets with `ValidateLiterals` on,
  instead of translating without a diagnostic, so a library that translated without errors can now fail to translate.
  C# generated from that ELM evaluated such a literal to null, or rounded it silently when it had 29 or more digits
  after the decimal point. This matches what [#2009](https://github.com/FirelyTeam/firely-cql-sdk/issues/2009) did for
  quantities. `ValidateLiterals` still switches off the errors for Integer and Long literals that do not fit their
  type, and the two Decimal warnings. ([#2151](https://github.com/FirelyTeam/firely-cql-sdk/issues/2151))
- **CQL to ELM translation** — Integer and Long literals are now parsed independently of the current culture.
  ([#2151](https://github.com/FirelyTeam/firely-cql-sdk/issues/2151))
