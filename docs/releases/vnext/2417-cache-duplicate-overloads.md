## Fixes

- **Compiler, packaging and translator** — ELM that declares a function twice with the same operand types, as
  QICore-based ELM such as `QICoreCommon` 2.0.000 does for overloads that differ only by a profile of the same
  resource, no longer fails with "Cannot combine functions … into an overload, as they are not unique" when the
  libraries were not compiled in the same process, for example when packaging ELM with `PackagingToolkit`. Nor does
  the translator any longer report such a library as unresolved when CQL includes it as an ELM reference library
  (`CqlToolkit.AddReferenceLibraries`). Both now treat such a pair as compilation does: an identical duplicate
  resolves to the first function, and a pair that differs is an error. Generated C# does not change
  ([#2417](https://github.com/FirelyTeam/firely-cql-sdk/pull/2417),
  [#2111](https://github.com/FirelyTeam/firely-cql-sdk/issues/2111)).

## Potentially Breaking

- **Compiler and packaging** — ELM that was not preprocessed is now checked as compilation checks it, so two kinds
  of it that packaged before now fail: a function declared again with the same operand types but a different body,
  access level, context, fluentness, external flag or result type, after other overloads of its name, fails with
  `LibraryHasConflictingOverloads` instead of joining the overloads; and a third or later overload with an operand
  that declares no type fails with `UntypedOperandInFunctionError` instead of being indexed
  ([#2417](https://github.com/FirelyTeam/firely-cql-sdk/pull/2417),
  [#2111](https://github.com/FirelyTeam/firely-cql-sdk/issues/2111)).
