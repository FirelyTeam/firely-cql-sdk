## Fixes

- **CQL to ELM translation** — the type of a model element is resolved the same way in property navigation and in an
  instance selector, whichever way the model info declares it: a `typeSpecifier` or `elementTypeSpecifier` child, or a
  `type` or `elementType` attribute. `(x as Concept).codes`, which the system model declares with a `typeSpecifier`
  child, no longer throws `InvalidOperationException`, and an instance selector can set an element declared as an
  interval or another non-list type specifier. An element whose type cannot be resolved, because the model info gives
  none or names a model that is not available, is a translation error, no longer an exception that aborts translation
  of the library. (#2011, #1674)
