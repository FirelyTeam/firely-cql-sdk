## Potentially Breaking

- **CQL to ELM translation** — a fluent function called with ordinary call syntax, such as `Bar.Conflict(1)` or
  `Conflict(1)` for a function defined as `define fluent function Conflict(x Integer)`, is now reported as an error,
  as the Java translator reports it: a fluent function can only be invoked with fluent syntax (`1.Conflict()`). A call
  in a `sort by` that applies to the sorted element, such as `sort by Conflict()`, is still accepted. CQL that called
  a fluent function this way translated before and now fails. ([#1996](https://github.com/FirelyTeam/firely-cql-sdk/issues/1996))
