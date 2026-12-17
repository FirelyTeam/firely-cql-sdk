## Potentially Breaking

- **CQL to ELM translation** — an implicit conversion of a model type that the model info declares as a function of a
  helper library, such as `FHIR.date` to `Date` through `FHIRHelpers.ToDate`, is now a translation error at the
  converted expression when that library is not included under its own name (for example
  `include FHIRHelpers version '4.0.1'`). The error names the conversion and the library to include. Before, the ELM
  called the function in a library it had no include for, and failed only when it was compiled. The reference
  translator reports an error here too. ([#2174](https://github.com/FirelyTeam/firely-cql-sdk/issues/2174))
