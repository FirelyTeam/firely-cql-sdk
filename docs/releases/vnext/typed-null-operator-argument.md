## Fixes

- **Code generator** — A null that ELM from the reference translator writes as an `As` naming its type over a `Null`
  now compiles as an operand. The generated C# passed it to an operator as a bare `default`, which is ambiguous between
  overloads for `true and null`, for `or`, `xor` and `implies` over two nulls, and for an interval selector with two
  null boundaries such as `Interval[1, 10] = Interval(null, null)`; and it left `'a' & null`, `Coalesce` with such a
  null first and `if null then …` without a type. As an operator argument the null is now written with the parameter's
  type, as `(bool?)default`, and as the first operand of a coalesce or as a condition it folds away. CQL evaluation
  results do not change for libraries that compiled before. `GeneratorToolVersion` is now 6.6.1.0; of the checked-in
  libraries only the two `FHIRHelpers` files change, in the four interval selectors of `ToInterval` that have one null
  boundary (#2090).
