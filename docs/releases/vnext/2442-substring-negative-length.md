## Potentially Breaking

- **Runtime** — `Substring` gives an empty string for a negative length when the start index is in range:
  `Substring('abc', 1, -1)` is `''`, where it was `null`. A null or out-of-range start index still gives `null`.
  This follows FHIRPath and the CQL conformance suite. Because CQL evaluation results change, this forces at least
  a MESO version bump ([docs/versioning.md](../../versioning.md))
  ([#2441](https://github.com/FirelyTeam/firely-cql-sdk/issues/2441),
  [#2442](https://github.com/FirelyTeam/firely-cql-sdk/pull/2442)).
