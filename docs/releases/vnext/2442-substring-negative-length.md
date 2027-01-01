## Potentially Breaking

- **Runtime** — `Substring` with a start index in range and a negative length now gives an empty string; it gave
  `null`. A length of zero already gave an empty string. CQL 1.5.3 Errata 2 (Appendix B - CQL Reference, Substring)
  does not say what a negative length gives; the change follows FHIRPath, where a zero or negative length gives an
  empty string, and the test `SubstringNegativeLength` of cqframework/cql-tests#245
  ([FHIR-60594](https://jira.hl7.org/browse/FHIR-60594) proposes the same wording for CQL). This changes CQL
  evaluation results:
  - `Substring('abc', 1, -1)` is `''` (it was `null`).

  A null or out-of-range start index still gives `null`, whatever the length: `Substring('abc', 3, -1)` is `null`.
  Because CQL evaluation results change, this forces at least a MESO version bump ([versioning](../../versioning.md)).
  ([#2442](https://github.com/FirelyTeam/firely-cql-sdk/pull/2442),
  [#2441](https://github.com/FirelyTeam/firely-cql-sdk/issues/2441))
