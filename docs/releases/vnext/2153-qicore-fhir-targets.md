## Potentially Breaking

- **CQL to ELM translation** — the ELM of a library that uses a profiled model, such as QICore or US Core, or that
  includes a library that does, writes each type of that model as the type it maps to, as the reference translator does: in the namespace of the model's `targetUrl`, named
  after the class's `target` where it has one. `QICore.ConditionEncounterDiagnosis` is written as
  `{http://hl7.org/fhir}Condition` in result types, operand types, signatures, casts and retrieves, and each member of a
  choice is mapped on its own. The `using` of such a model names its `targetUrl`, and its `targetVersion`, so a `using`
  of QICore names no version. A retrieve names the class's `identifier` as its `templateId`, such as the QICore profile
  URL, instead of a URL built from the type name. The translator still type-checks against the profiles: a function
  declared on one profile does not accept another profile of the same FHIR type. This removes the QICore-namespace
  types the ELM-to-C# compiler cannot resolve; ELM that reaches a profile's extensions or slices still does not compile, which is
  [#407](https://github.com/FirelyTeam/firely-cql-sdk/issues/407). ([#1741](https://github.com/FirelyTeam/firely-cql-sdk/issues/1741))
- **CQL to ELM translation** — two overloads of a function in one library that differ only by profiles of the same
  base type, such as `isCommunity(MedicationRequest)` and `isCommunity(MedicationNotRequested)` in `QICoreCommon`
  2.0.000 on QICore 4.1.1, are now a translation error on the later one: their ELM signatures are the same, so a call
  cannot tell them apart. The Java translator writes that ambiguous ELM without an error.
  ([#1741](https://github.com/FirelyTeam/firely-cql-sdk/issues/1741))
- **CQL to ELM translation** — a retrieve of a class that its model declares not retrievable, such as `[Address]`, is
  now a translation error. `context Patient` resolves to the class the model's `contextInfo` declares for the context,
  such as `PatientProfile` in US Core. ([#1741](https://github.com/FirelyTeam/firely-cql-sdk/issues/1741))
