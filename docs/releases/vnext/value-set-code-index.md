## Performance

- **Runtime (`Hl7.Cql.Runtime`, `Hl7.Cql.Fhir`)** — Testing whether a code, given as a code and a code system or as a
  string, is in a value set allocates nothing and takes less time. `InMemoryValueSet` with the default comparer answers
  such a test from an index by code system and code, and the dictionary that `ToValueSetDictionary` makes finds a value
  set by its canonical in a read-only table. The results of the tests are the same, and a value set that is added to
  the dictionary later is found as before. No public API change; generated C# is unchanged. (#NNNN)
