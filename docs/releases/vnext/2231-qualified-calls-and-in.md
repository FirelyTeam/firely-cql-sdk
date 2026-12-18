## Potentially Breaking

- **CQL to ELM translation** — A call qualified by the alias of an included library, such as `L.Union({1}, {2})`,
  searches only that library, as the spec says: it calls a function the library defines, and is reported with
  `Could not resolve call to operator` when the library defines none that applies. It used to fall back to the System
  operator of that name, so `L.Union({1}, {2})`, `L.Exists({1})` or `L.ToString(1)` translated although `L` defines no
  such function. ([#2231](https://github.com/FirelyTeam/firely-cql-sdk/issues/2231))
- **CQL to ELM translation** — An interval on the left of `in`, as in `Interval[2, 3] in Interval[1, 4]`, with or
  without a precision (`in day of`), is reported at translation time: the spec's `in` takes a point and an interval or
  an element and a list. It used to translate to an `In` over two intervals that the ELM-to-C# backend cannot bind.
  `included in` and `during` test whether an interval lies within another.
  ([#2260](https://github.com/FirelyTeam/firely-cql-sdk/issues/2260))
