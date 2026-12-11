## Fixes

- **Code generator** — A null that ELM from the reference translator writes as an `As` naming its type over a `Null`
  now compiles as an operand. The generated C# passed it to an operator as a bare `default`, which is ambiguous between
  overloads for `true and null`, for `or`, `xor` and `implies` over two nulls, and for an interval selector with two
  null boundaries such as `Interval[1, 10] = Interval(null, null)`; and it left `'a' & null`, `Coalesce` with such a
  null first and `if null then …` without a type. Every operator argument that prints as a bare null is now written
  with the parameter's type, as `(bool?)default`; left of a coalesce or as a condition such a null folds away, a null
  check of it is `true`, and as the source of a property it is written with its type. CQL evaluation results do not
  change for libraries that compiled before. `GeneratorToolVersion` is now 6.6.1.0; of the checked-in libraries only
  the two `FHIRHelpers` files change, in the four interval selectors of `ToInterval` that have one null boundary
  (#2090). Not covered: such a null as the argument of a CQL function that has overloads (#2094); and such a null
  of a value type beside a literal in a branch of a conditional or as a later argument of `Coalesce`, where it still
  evaluates to `0` or `false` (#2082).
