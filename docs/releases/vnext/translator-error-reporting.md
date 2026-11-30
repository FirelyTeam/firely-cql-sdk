## Fixes

- **CQL to ELM translation** — every translation error now names the library it was found in, through `libraryId`,
  `libraryVersion` and, for a library with a namespace, `librarySystem`, as in the Java translator. (#1751)
- **CQL to ELM translation** — when two overloads of a function have the same operand types only because an operand
  type could not be resolved, for example because the model is not available, the unresolved operand types are
  reported, no longer a redefinition of the function. (#877)
