## Potentially Breaking

- **CQL to ELM translation** — A call in method syntax that several fluent functions of a library take equally well is
  now reported as ambiguous, as a call in function syntax is. It used to go to the fluent function of a library included
  later, or to the FHIRPath method `descendents`, if that took the arguments. The same holds for a call in a `sort by`
  that is one on the sorted element, which used to go to a function that took it in function syntax. The FHIRPath method
  `descendants` is now known under that name, the one the specification gives it, as well as under `descendents`, the
  spelling of the ELM schema; both translate to the ELM node `Descendents`, which the runtime evaluates only for null.
  `x.descendants()` therefore no longer goes to a fluent function `descendants` of an included library, only to one of
  the library itself. A function that hides a System operator or FHIRPath method of its name is now reported with a
  warning for every overload that does, not only for the first one of a name, and the warning for a `fluent` function
  that hides a System operator says what happens to a call in function syntax.
  ([#2291](https://github.com/FirelyTeam/firely-cql-sdk/issues/2291))

## Fixes

- **CQL to ELM translation** — An own function `descendants` or `descendents` is reported as hiding the FHIRPath method
  of its name only when it is `fluent` and shares a call with it. The error of a call in method syntax to a function that is not `fluent`
  names that function: a System operator, a function of the library itself or one of an included library. A call that
  several functions take equally well is reported as ambiguous only when it can call more than one of them: where they
  need the other syntax, or are private to an included library, it has the error of a call to one such function.
  ([#2291](https://github.com/FirelyTeam/firely-cql-sdk/issues/2291))
