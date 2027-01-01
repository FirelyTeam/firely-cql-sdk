## Potentially Breaking

- **Runtime** — `Split` with an empty separator gives the individual characters: `Split('ABC', '')` is
  `{ 'A', 'B', 'C' }`, where it was `{ 'ABC' }`. A character is a Unicode code point, as for `ToChars`. The empty
  string stays one element, so `Split('', '')` is still `{ '' }`, and a null separator still gives the unsplit
  string. CQL 1.5.3 does not say what an empty separator does; HL7 ticket
  [FHIR-57841](https://jira.hl7.org/browse/FHIR-57841) proposes this reading, and the CQL conformance suite tests
  it. This changes CQL evaluation results; the generated C# is unchanged. Because CQL evaluation results change,
  this forces at least a MESO version bump ([docs/versioning.md](../../versioning.md))
  ([#2446](https://github.com/FirelyTeam/firely-cql-sdk/pull/2446),
  [#2444](https://github.com/FirelyTeam/firely-cql-sdk/issues/2444)).
