## Fixes

- **CQL to ELM translation** — A type qualified with the name of a model the library does not use, such as
  `FHIR.string` in a library that uses only QICore or US Core, now translates when a model the library itself uses maps
  onto that model through its `targetUrl`, as QICore and US Core map onto FHIR. The ELM names the type in that model's
  namespace, `{http://hl7.org/fhir}string`, and adds no `using`, which is the ELM the Java translator writes for such a
  library in the CMS corpus. The translator gives a warning on the type name, since the specification requires a
  `using FHIR` for it. In a library that uses no such model the qualifier stays an error, also when the library
  includes a library that uses FHIR, since models are not included from referenced libraries.
  ([#2180](https://github.com/FirelyTeam/firely-cql-sdk/issues/2180))
- **CQL to ELM translation** — An unqualified type name that two models the library uses both declare, such as
  `AllergyIntolerance` in a library that uses QICore and US Core, now gets a warning on the type name. It names the
  models that declare it and the one that was taken, the first the library declares, and says that the specification
  requires a qualifier. The ELM is unchanged, and a library with only this warning still translates without errors.
  ([#2201](https://github.com/FirelyTeam/firely-cql-sdk/issues/2201))
- **CQL to ELM translation** — An `is` whose operand is always of the tested type, and which is therefore translated
  as a test for null, now reports the problems with the tested type, such as a type name that cannot be resolved
  (`5 is Foo.Bar`). Such a library used to translate without errors.
  ([#2180](https://github.com/FirelyTeam/firely-cql-sdk/issues/2180))
