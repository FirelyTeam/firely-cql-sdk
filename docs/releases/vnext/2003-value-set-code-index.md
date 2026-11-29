## Breaking

- **Runtime (`Hl7.Cql.Fhir`)** — The public surface of `ValueSetSource` is reduced to its constructor, the members of
  `IValueSetDictionary`, `Load(canonical)` and `Add(canonical, codes)`. The class is sealed. `Intern`, `Add(ValueSet)`
  and `Add(IEnumerable<ValueSet>)` are removed, and `Add(canonical, codes)` returns nothing. To use `ValueSet` resources,
  call `ToValueSetDictionary` on them or give the source a resource resolver that holds them; to read the codes of a
  value set, call `Load` or `TryGetCodesInValueSet`. A code that the source reads from an expansion is a `CqlCode` of
  its own with the letter case of that expansion: the source does not replace it with the code that another value set
  held first and that is equal ignoring case. (#2003)

## Performance

- **Runtime (`Hl7.Cql.Runtime`, `Hl7.Cql.Fhir`)** — Testing whether a code, given as a code and a code system or as a
  string, is in a value set allocates nothing and takes less time. `InMemoryValueSet` with the default comparer answers
  such a test from an index by code system and code, and `ValueSetSource` finds a value set by its canonical in a
  read-only table that it keeps up to date by itself. The results of the tests are the same, and a value set that is
  added or resolved later is found as before. Generated C# is unchanged. (#2003)
