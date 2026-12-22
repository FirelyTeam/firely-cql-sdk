## Fixes

- **CQL to ELM translation** — The messages on a call are worded alike: a call is written as its name and argument
  types, `Name(T1, T2)`, without labelling the callee an operator or a function, and "function" is kept for the
  functions an author defines. "Could not resolve call to operator X with signature (A, B)." is now "Could not resolve
  call to X(A, B).", "Call to operator X(A, B) is ambiguous with:" is now "Call to X(A, B) is ambiguous with:", a fluent
  function called without fluent syntax reports "Function X(A) is a fluent function and can only be invoked with fluent
  syntax.", and a function that is not fluent called with fluent syntax reports "Call to X(A) uses fluent syntax, but its
  definition is not marked as fluent.". Error codes, severities and where the messages are reported are unchanged; a
  tool that matches on the old texts needs updating.
  ([#2241](https://github.com/FirelyTeam/firely-cql-sdk/issues/2241))
- **CQL to ELM translation** — The warning on an `intersect` or `except` of lists without a type in common names the
  operator as the author wrote it: `exclude` for the method `.exclude()`, `Intersect` and `Except` for the functions.
  ([#2243](https://github.com/FirelyTeam/firely-cql-sdk/issues/2243))
- **CQL to ELM translation** — The error on an interval on the left of `in` with an interval on the right, as in
  `Interval[2, 3] in Interval[1, 4]`, suggests `included in`, with the precision written: `in day of` suggests
  `included in day of`. ([#2277](https://github.com/FirelyTeam/firely-cql-sdk/issues/2277))
