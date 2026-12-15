## Fixes

- **CQL to ELM translation** — a translation error names the library it was found in, through `libraryId`,
  `libraryVersion` and, for a library with a namespace, `librarySystem`. The Java translator fills `libraryId` and
  `libraryVersion` the same way. An error of an included library that the including library reaches through a reference
  keeps the included library's name and position, whichever library is translated first. An error in the ELM of a
  reference library, added through `AddReferenceLibraries`, that names no library is named after that library, in the
  ELM the caller supplied, once a library that includes it is translated and unless it has conflicting names; it keeps
  the position the ELM gives it. A library-level error now states its severity. ([#1751](https://github.com/FirelyTeam/firely-cql-sdk/issues/1751))
- **CQL to ELM translation** — when a function cannot be added because its operand types clash with another overload,
  and one of its operand types could not be resolved, for example because the model is not available, the unresolved
  operand types are reported, no longer a redefinition of the function, unless its name and operand types are written
  the same as those of a function defined before it. The operand errors of a function that is left
  out because its name is taken are reported too. The exception thrown for overloads that cannot be combined names each
  overload with its operand types. ([#877](https://github.com/FirelyTeam/firely-cql-sdk/issues/877))
- **CQL to ELM translation** — an instance selector that sets an element whose model info declares a list without an
  element type reports an error, no longer an `ArgumentNullException`. ([#1674](https://github.com/FirelyTeam/firely-cql-sdk/issues/1674))
