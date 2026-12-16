## Fixes

- **CQL to ELM translation** — the type of a model element is resolved the same way in property navigation and in an
  instance selector, whichever way the model info declares it: an `elementTypeSpecifier` child or `elementType`
  attribute, or the deprecated `typeSpecifier` child or `type` attribute; the first of these that is present declares
  the type. `(x as Concept).codes`, which the system model declares with a `typeSpecifier` child, no longer throws
  `InvalidOperationException`, and an instance selector can set an element declared as an interval or another non-list
  type specifier. An element whose type cannot be resolved, because the model info gives none, names a model that is not
  available, names a type its model does not have, or uses a kind of type specifier the translator does not support, is
  a translation error, no longer an exception that aborts translation of the library. Navigating to such an element on a
  choice, or on the sorted element of a query, reports that error rather than treating the element as absent.
  ([#2011](https://github.com/FirelyTeam/firely-cql-sdk/issues/2011), [#1674](https://github.com/FirelyTeam/firely-cql-sdk/issues/1674))
