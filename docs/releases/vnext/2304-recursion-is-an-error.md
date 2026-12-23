## Fixes

- **CQL to ELM translation** — A function that calls itself, or functions that call each other, are reported with
  `Cannot resolve reference to expression or function f because it results in a circular reference.` on the call that
  closes the cycle, where the translation used to throw an `InvalidOperationException`. CQL allows no cycles, also when
  the function declares its return type. The other definitions of the library are translated. An overloaded function is
  named with its operand types, such as `f(Integer)`; a call to another overload of the same name is no cycle. A
  reference by name, from outside a cycle, to a function or expression in it now has the error too, also when an included
  CQL library defines the cycle. The call that closes the cycle is written to ELM under the function's name with its
  operand types, so C# generation fails on it, unless the library defines a function of that name, rather than producing
  a function that calls itself without end.
  A member read from a call that is an error and has the type `Any`, such as `foo(1).value`, no longer adds
  `Member 'value' not found for type Any.` ([#2304](https://github.com/FirelyTeam/firely-cql-sdk/issues/2304))
