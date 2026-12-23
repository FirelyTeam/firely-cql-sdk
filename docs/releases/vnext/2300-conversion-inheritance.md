## Potentially Breaking

- **CQL to ELM translation** — An implicit conversion that a model declares is only available in a library that has a
  `using` for that model. A library that uses only another model, and converts a value of the first one implicitly,
  such as a value an included library returns, now gets an error that the call could not be resolved: add the `using`.
  ([#2300](https://github.com/FirelyTeam/firely-cql-sdk/issues/2300))

## Fixes

- **CQL to ELM translation** — A class takes the implicit conversion that a model declares for one of its base classes at
  any depth, and also when the base class is in another model, whatever the order in which the models are loaded; it
  used to take only that of its direct base class in the same model. A class's own conversion wins over an inherited
  one, and that of a nearer base class over that of a more distant one. The classes of the bundled FHIR, QICore and
  US Core model infos have the same conversions as before. ([#2300](https://github.com/FirelyTeam/firely-cql-sdk/issues/2300))
