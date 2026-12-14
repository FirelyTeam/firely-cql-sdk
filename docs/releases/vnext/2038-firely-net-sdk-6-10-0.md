## Dependency Updates

- **Runtime (`Hl7.Cql.Fhir`)** — `FirelyNetVersion`: `6.9.0` → `6.10.0`, bumping `Hl7.Fhir.Base` and `Hl7.Fhir.R4` for
  `Hl7.Cql.Fhir`, `Hl7.Cql.Packaging`, `Hl7.Cql.Packager` and the demo projects. A consumer with its own direct
  reference to the Firely .NET SDK should move it to `6.10.0` as well, and one that pins `Fhir.Metrics` needs `1.4.2`
  or later. No public API or generated C# output changes with it, but two behavior changes in `6.10.0` reach the
  SDK (#2038):
  - Reading a FHIR `code`, `dateTime`, `date`, `time`, `instant`, `integer64` or `base64Binary` on several threads at
    once, while its value has not been parsed yet (as after deserializing without validation), no longer returns
    `null` or throws for a valid value. A host that evaluates CQL over the same resources on several threads no
    longer sees such a value convert to `null`. Single-threaded results are unchanged.
  - The Firely .NET SDK no longer accepts a comma as the fraction separator of seconds, which can change CQL
    evaluation results for data that carries such a value. A FHIR `time` such as `12:30:15,5` or a `dateTime` such
    as `2024-01-01T12:30:15,5Z` now converts to `null`, where it converted to a CQL value before. An `instant`
    written that way now makes the conversion throw the Firely .NET SDK's `CodedValidationException`, where it
    converted to a value without its fraction before. A value written with a dot is unchanged.
