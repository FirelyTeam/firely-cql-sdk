## Performance

- **Runtime** — `Distinct` over a list or an array of at most 16 elements compares two elements
  only when their hash codes are the same and builds no hash set. When it removes nothing, its
  result is the list itself instead of a copy, so the result can be a `List<T>` where it was an
  array, and it can be a list that belongs to a FHIR resource, such as `Claim.Item`. For a
  FHIR element it first compares a hash code made from the element's own primitive children, and
  computes the hash code over all children only for elements where that one is the same. The
  elements that are kept and their order are unchanged.
  ([#2481](https://github.com/FirelyTeam/firely-cql-sdk/pull/2481), for
  [#2476](https://github.com/FirelyTeam/firely-cql-sdk/issues/2476))
