## Fixes

- **CQL to ELM translation** — the function form `ConvertQuantity(argument, unit)`, which reported "could not resolve
  function", now translates to the same `ConvertQuantity` node as `convert <quantity> to <unit>` and evaluates per
  CQL §9.B. This changes CQL evaluation results for those expressions. `GeneratorToolVersion` is unchanged: generated
  code calls the existing `ICqlOperators.ConvertQuantity` (#2032).
