## Fixes

- **Compiler and packaging** — ELM that declares a function twice with the same operand types, as QICore-based ELM
  such as `QICoreCommon` 2.0.000 does for overloads that differ only by a profile of the same resource, no longer
  fails with "Cannot combine functions … into an overload, as they are not unique" when the libraries were not
  compiled in the same process, for example when packaging ELM with `PackagingToolkit`. The definition cache now
  treats such a pair as compilation does: an identical duplicate resolves to the first function, and a pair that
  differs fails with `LibraryHasConflictingOverloads`. Generated C# does not change
  ([#2417](https://github.com/FirelyTeam/firely-cql-sdk/pull/2417),
  [#2111](https://github.com/FirelyTeam/firely-cql-sdk/issues/2111)).
