## Fixes

- **CQL to ELM translation** — A function that calls itself, or functions that call each other, are reported with
  `Cannot resolve reference to expression or function f because it results in a circular reference.` on the call that
  closes the cycle, where the translation used to throw an `InvalidOperationException`. CQL allows no cycles, also when
  the function declares its return type. The other definitions of the library are translated. An overloaded function is
  named with its operand types, such as `f(Integer)`; a call to another overload of the same name is no cycle. A
  definition that references a function or expression in a cycle from outside it now has the error too.
  ([#2304](https://github.com/FirelyTeam/firely-cql-sdk/issues/2304))
