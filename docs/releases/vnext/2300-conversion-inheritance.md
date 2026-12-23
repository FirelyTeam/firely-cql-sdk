## Potentially Breaking

- **CQL to ELM translation** — An implicit conversion that a model declares, such as `FHIR.string` to `String`, is
  only available in a library that has a `using` for that model, before the definition that needs it. This affects a
  library that uses only another model, such as QICore, and names a FHIR type itself or gets a FHIR value from a
  library it includes. An operator or function call that needs the conversion is now an error that the call could not
  be resolved, and so is a parameter default, a declared return type or an element of an instance that needs it. Where
  values of different types are combined (`if`, `case`, a list selector, `union`, `intersect` and `except`), the FHIR
  value stays as it is, without an error, so the result can have another type and value. Add the `using` to get the
  conversion. Two cases convert without it: the operand of a `ConvertsTo` operator, and the FHIR values of a library
  that uses a model such as QICore or US Core and includes ELM that was translated from such a model, because that ELM
  names FHIR types. ([#2300](https://github.com/FirelyTeam/firely-cql-sdk/issues/2300))

## Fixes

- **CQL to ELM translation** — A class takes the implicit conversion that a model declares for one of its base classes
  at any depth, and also when the base class is in another model, whatever the order in which the models are loaded;
  it used to take only that of its direct base class in the same model. A class's own conversion wins over an
  inherited one, and that of a nearer base class over that of a more distant one. A `ConvertsTo` operator takes the
  conversion of the nearest class that has one, also when a more distant class converts to another type. The classes
  of the bundled FHIR, QICore and US Core model infos have the same conversions as before.
  ([#2300](https://github.com/FirelyTeam/firely-cql-sdk/issues/2300))
