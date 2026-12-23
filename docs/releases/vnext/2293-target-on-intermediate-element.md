## Fixes

- **CQL to ELM translation** — an element whose model info gives it a `target` of the form `%value.<name>`, with any
  single name, is read through that member, on every segment of a path. With `target="%value.wrapped"` on `birth`,
  `Patient.birth.date` is now written as `date` of `wrapped` of `birth`, as the reference translator writes it. Before,
  only the target `%value.value` was applied, and any other name was ignored. No model info bundled with the SDK has such
  a target, so only libraries that use a model info of their own are affected. As for `%value.value`, an element of a
  choice is read this way only where every alternative that has it gives it the same target, and it is a single
  value in each or a list of the same type in each. A dotted birth-date path of the model info, as the `AgeIn…`
  operators read it, applies no target. Other `target` forms, such as a path of more than
  one name, a `FHIRHelpers` conversion or an extension, are still not interpreted
  ([#407](https://github.com/FirelyTeam/firely-cql-sdk/issues/407)).
  ([#2293](https://github.com/FirelyTeam/firely-cql-sdk/issues/2293))
