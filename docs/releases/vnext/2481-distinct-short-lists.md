## Performance

- **Runtime** — `Distinct` over a list or an array of at most 16 elements compares two elements
  only when their hash codes are the same and builds no hash set. When it removes nothing, its
  result is the list itself instead of a copy, so the result can be a `List<T>` where it was an
  array, and it can be a list that belongs to a FHIR resource, such as `Claim.Item`. The hash
  code of a FHIR element is computed without boxing its children. The elements that are kept
  and their order are unchanged.
  ([#2481](https://github.com/FirelyTeam/firely-cql-sdk/pull/2481), for
  [#2476](https://github.com/FirelyTeam/firely-cql-sdk/issues/2476))
