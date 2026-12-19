## Potentially Breaking

- **CQL to ELM translation** — A call qualified by the alias of an included library, such as `L.Union({1}, {2})`,
  searches only that library, as the spec says: it calls a function the library defines, and is reported with
  `Could not resolve call to operator` when the library defines none that applies. It used to fall back to the System
  operator of that name, so `L.Union({1}, {2})`, `L.Exists({1})` or `L.ToString(1)` translated although `L` defines no
  such function. ([#2231](https://github.com/FirelyTeam/firely-cql-sdk/issues/2231))
- **CQL to ELM translation** — An interval on the left of `in`, as in `Interval[2, 3] in Interval[1, 4]`, with or
  without a precision (`in day of`), is reported at translation time, and so is a model value that converts to an
  interval, such as a FHIR `Period`: the spec's `in` takes a point and an interval or an element and a list. It used to
  translate to an `In` over two intervals that the ELM-to-C# backend cannot bind. `included in` and `during` test
  whether an interval lies within another. The reference translator accepts the phrase and tests whether the left
  interval equals the right one. ([#2260](https://github.com/FirelyTeam/firely-cql-sdk/issues/2260))
- **CQL to ELM translation** — A FHIR `Period` in a timing phrase with a quantity offset, such as
  `E.period 3 days or less before X`, is reduced to its start or end, as an interval is. It used to translate to an
  `In` over two intervals that the ELM-to-C# backend cannot bind.
  ([#2260](https://github.com/FirelyTeam/firely-cql-sdk/issues/2260))
