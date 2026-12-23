## Fixes

- **CQL to ELM translation** — A value of a subtype is passed to a function as it is, without an `As` to the declared
  type of the operand: a FHIR `Communication` for a `DomainResource`, or a `SimpleQuantity` for a `Quantity`. The
  signature of the call still names the declared type. The cast stays where the generated C# needs it: for a type that
  holds a System value, such as `integer`, and for `BackboneElement`.
  ([#2312](https://github.com/FirelyTeam/firely-cql-sdk/issues/2312))
