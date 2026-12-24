## Potentially Breaking

- **CQL to ELM translation** — A call in method syntax, and a call in a `sort by` that is one on the sorted element, that
  is ambiguous over the fluent functions of a library is now reported as ambiguous, as a call in function syntax is. It
  used to go to the fluent function of a library included later that took the arguments, or in a `sort by` to a function
  that took them in function syntax, if there was one. A function that hides a System operator or FHIRPath method of its
  name is now reported with a warning for every overload that does, not only for the first one of a name, and the warning
  for a `fluent` function says what happens to a call in function syntax.
  ([#2291](https://github.com/FirelyTeam/firely-cql-sdk/issues/2291))

## Fixes

- **CQL to ELM translation** — The FHIRPath method `descendants` can be called under the name the specification gives it,
  as well as under `descendents`, the spelling of the ELM schema; both translate to the ELM node `Descendents`. An own
  function hides the method only when it is `fluent` and takes a call without further arguments. The error of a call in
  method syntax to a function that is not `fluent` names that function: a System operator, a function of the library
  itself or one of an included library. A call in method syntax that several functions take, none of them `fluent`, is
  reported with that error too, where it used to be reported as ambiguous between functions that method syntax cannot
  call.
  ([#2291](https://github.com/FirelyTeam/firely-cql-sdk/issues/2291))
