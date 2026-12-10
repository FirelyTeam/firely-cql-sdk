## Fixes

- **CQL to ELM translation** — `is` now gives `true` for a non-null operand whose declared type is a proper subtype of
  the tested type, such as `Interval[1, 2] is Interval<Any>` and `{ Interval[1, 2] } is List<Interval<Any>>`, which
  evaluated to `false`. The translator emits `not (operand is null)` for these instead of an `Is` node. This changes
  CQL evaluation results for those expressions. `GeneratorToolVersion` is unchanged. An operand typed `Any` is still
  tested at run time (#2046) (#2047).
