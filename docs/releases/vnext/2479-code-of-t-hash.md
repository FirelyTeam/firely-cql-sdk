## Fixes

- **Runtime (`Hl7.Cql.Fhir`)** — Two equal FHIR codes bound to an enumeration (`Code<T>`) now have
  the same hash code. Before, `Distinct`, `Union`, `Except`, `Intersect` and a query with a
  `return` clause kept equal elements that were such a code or held one, for example two equal
  `Money` values with a `currency`. Results of these operators over such elements can therefore
  hold fewer elements than before.
  ([#2479](https://github.com/FirelyTeam/firely-cql-sdk/pull/2479), for
  [#2474](https://github.com/FirelyTeam/firely-cql-sdk/issues/2474))
