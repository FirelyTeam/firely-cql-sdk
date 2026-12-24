## Fixes

- **CQL to ELM translation** — A `conversionInfo` of a model info that gives its types only as `fromTypeSpecifier` and
  `toTypeSpecifier`, which the model info schema allows, is registered like one that gives them as `fromType` and
  `toType`. A specifier the translator cannot use, such as a choice, is reported with a message that names the conversion
  function and the model. Before, loading such a model info failed on a null reference.
  ([#2302](https://github.com/FirelyTeam/firely-cql-sdk/issues/2302))
- **CQL to ELM translation** — `IModelProvider.AllTypes` leaves out a model info without any `typeInfo` instead of failing
  on a null reference. ([#2302](https://github.com/FirelyTeam/firely-cql-sdk/issues/2302))
- **CQL to ELM translation** — A model whose name continues that of another after a dot, such as `M.X` next to `M`, counts
  as another model: a conversion that its classes inherit from `M` needs a `using` for `M`. No bundled model has such a
  name. ([#2334](https://github.com/FirelyTeam/firely-cql-sdk/issues/2334))
