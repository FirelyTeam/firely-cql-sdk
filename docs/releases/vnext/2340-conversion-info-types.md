## Potentially Breaking

- **CQL to ELM translation** — Loading a model info fails when one of its conversions cannot be used, with a message that
  names the conversion function, the model and the type. This now includes a `conversionInfo` whose `fromType` names no
  class of the model, which was left out silently, and one that converts to a type that none of the configured models has,
  such as a misspelled `System.Quantty`, which was accepted silently or stopped a translation with an unhandled exception.
  To migrate, correct the type or remove the `conversionInfo`, or configure the model that the type belongs to. No bundled
  model has such a conversion.
  ([#2340](https://github.com/FirelyTeam/firely-cql-sdk/issues/2340),
  [#2341](https://github.com/FirelyTeam/firely-cql-sdk/issues/2341))
- **CQL to ELM translation** — Where a `conversionInfo` of a model info gives both a type name and a type specifier, the
  type specifier is used and the name is not read; before, the name was used. No bundled model has such a conversion.
  ([#2340](https://github.com/FirelyTeam/firely-cql-sdk/issues/2340))

## Fixes

- **CQL to ELM translation** — The message for a conversion that a model info defines twice names the function that
  defines it first; before, it named the second one.
  ([#2341](https://github.com/FirelyTeam/firely-cql-sdk/issues/2341))
- **CQL to ELM translation** — A conversion of a model info to a type outside the System model, or to an interval of such
  a type, is found whichever way the model info names its types. Before, a conversion to an interval of such a type, for
  example `Interval<FHIR.dateTime>`, could stop a translation with an unhandled exception.
  ([#2341](https://github.com/FirelyTeam/firely-cql-sdk/issues/2341))
