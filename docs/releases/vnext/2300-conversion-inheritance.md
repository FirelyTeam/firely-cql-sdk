## Fixes

- **CQL to ELM translation** — A class takes the implicit conversion that a model declares for one of its base classes
  at any depth, and also when the base class is in another model, whatever the order in which the models are loaded.
  It used to take only that of its direct base class in the same model. A conversion inherited from another model is
  available in a library after its `using` for that model. A class's own conversion wins over an inherited one, and
  that of a nearer base class over that of a more distant one. A `ConvertsTo` operator takes the conversion to a
  single value of the nearest class that has one, also when a more distant class converts to another type. For a model
  info in which more classes now have a conversion, results can change: `if A then P else 5 'a'` is a `Quantity`
  instead of a choice, and a library that converts such a value must include the library with the conversion function.
  The classes of the bundled FHIR, QICore and US Core model infos have the same conversions as before.
  ([#2300](https://github.com/FirelyTeam/firely-cql-sdk/issues/2300))
