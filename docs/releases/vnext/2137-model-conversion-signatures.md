## Fixes

- **CQL to ELM translation** — an implicit conversion of a model type, such as `FHIR.id` to `String`, calls the helper
  library (`FHIRHelpers.ToString`) with the signature of the overload it resolves to, the argument's own type or the
  closest base type an overload takes. The call used to have no signature, which let the compiler pick an overload that
  does not take the argument: CQL such as the CMS NHSNHelpers library translated to C# that did not compile.
  ([#2137](https://github.com/FirelyTeam/firely-cql-sdk/pull/2137))
