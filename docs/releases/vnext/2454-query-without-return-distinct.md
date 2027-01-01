## Potentially Breaking

- **Code generator and runtime** — A query without a `return` clause now returns distinct
  results, as the specification says a query does by default; before, only a query with a
  `return` clause removed duplicates. This also applies to ELM from the Java translator,
  which writes no `return` element for such a query. `Count`, `Sum` and other operators over
  a query whose source holds duplicates can therefore give another result, and a retrieve
  that yields two resources of the same type and id now yields one. A query with an
  `aggregate` clause and a query with `return all` keep their duplicates. Generated C#
  changes for nearly every library (`GeneratorToolVersion` 7.0.1.0), so regenerate it.
  ([#2454](https://github.com/FirelyTeam/firely-cql-sdk/pull/2454), for
  [cqframework/cql-tests#234](https://github.com/cqframework/cql-tests/pull/234))
