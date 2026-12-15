## Fixes

- **Code generator** — A library with two functions of the same name and operand types converts to C# again when the
  two differ only in what does not change a call: `localId`, `locator`, annotations, operand names and how the operands
  are typed. QICore-based CQL declares such pairs when two overloads differ only by a QICore profile of the same
  resource, such as `isCommunity(MedicationRequest)` and `isCommunity(MedicationNotRequested)` in `QICoreCommon`
  2.0.000: the ELM types both operands as the FHIR resource. The first function is kept and the second dropped, as
  before 2.17.0; when their tags differ, the first function's tags are kept and a warning is logged. Such a library,
  and every library that included it, was dropped from conversion with the warning "Cannot combine functions … into an
  overload, as they are not unique". This corrects the 2.17.0 note on the removal of `AmbiguousOverloadCorrector`: the
  Java translator does emit two functions with identical operand types, when they differ only by a QICore profile.
  `GeneratorToolVersion` is now 6.6.2.0. ([#1889](https://github.com/FirelyTeam/firely-cql-sdk/issues/1889))

## Potentially Breaking

- **Code generator** — Two functions of a library with the same name and operand types that differ in their body,
  access level, context, fluentness, external flag or result type now fail preprocessing, with an error that says
  which of these differs and gives both functions' names and locations. In 2.17.0 to 2.20.x a call that carried its
  result type compiled against the first of them, with the second skipped and a warning logged, as the 2.17.0 note on
  `AmbiguousOverloadCorrector` says. ([#1889](https://github.com/FirelyTeam/firely-cql-sdk/issues/1889))
