## Potentially Breaking

- **CQL to ELM translation** — A call by name is resolved in the library's own functions first, and a System function
  or FHIRPath method comes into view only when no own function applies. In function syntax, an own function that takes
  the arguments only through an implicit conversion is now called where the System function of the same name used to
  win because it took them without one: with `define function First(L List<Decimal>)`, `First({1})` calls that
  function. In method syntax only a function defined as `fluent` applies: a function that is not fluent no longer
  takes a call such as `{1}.union({2})` from the FHIRPath method, which used to report that the function is not marked
  as fluent, and a fluent function of an included library is now called where a System function of the same name
  used to be found first and reported as not fluent. A function that hides a System function or FHIRPath method of its
  name, by taking a call that the System function or method also takes, is reported with a warning at the first
  definition that does.
  ([#2214](https://github.com/FirelyTeam/firely-cql-sdk/issues/2214))
