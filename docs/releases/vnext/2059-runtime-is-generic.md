## Potentially Breaking

- **Runtime** — `ICqlOperators` gains `Is<T>(object?)`. It has no default interface implementation, so a custom
  `ICqlOperators` implementation fails to compile until it is implemented (#2059).

## Fixes

- **Code generator and runtime** — `is` against a list or interval type with `Any` in it now follows the CQL subtype
  rules at run time, so `(Interval[1, 2] as Any) is Interval<Any>` and `({ 1, 2 } as Any) is List<Any>`, which
  evaluated to `false`, are `true`, also as the condition of an `if` or `case`. Generated code calls the new
  `ICqlOperators.Is<T>` for those targets and keeps a .NET type test for every other. This changes CQL evaluation
  results for those expressions, and `GeneratorToolVersion` is now 6.6.0.0; the output for every checked-in library is
  the same (#2059). Two cases are not covered yet: a target with a tuple type with `Any` in it, such as
  `List<Tuple { a Any }>`, is still `false`, and `as` and `cast` to these targets still give `null` or an error where
  `is` gives `true` (#2081).
