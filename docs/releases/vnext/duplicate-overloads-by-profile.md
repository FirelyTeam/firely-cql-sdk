## Fixes

- **Code generator** — A library with two functions of the same name and operand types converts to C# again. QICore-based
  CQL declares such pairs when two overloads differ only by a QICore profile of the same resource, such as
  `isCommunity(MedicationRequest)` and `isCommunity(MedicationNotRequested)` in `QICoreCommon` 2.0.000: the ELM types
  both operands as the FHIR resource. When the two bodies are the same ELM, ignoring `localId`, `locator` and
  annotations, the first is kept and the second dropped, as before 2.17.0. When the bodies differ, the library fails
  with an error that names both functions. Such a library, and every library that included it, was dropped from
  conversion with the warning "Cannot combine functions … into an overload, as they are not unique". This corrects the
  2.17.0 note on the removal of `AmbiguousOverloadCorrector`: the Java translator does emit two functions with identical
  operand types, when they differ only by a QICore profile. `GeneratorToolVersion` is now 6.6.2.0. ([#1889](https://github.com/FirelyTeam/firely-cql-sdk/issues/1889))
