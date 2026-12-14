## Potentially Breaking

- **Runtime** — `ICqlOperators` gains `ToChars(string?)`. It has no default interface implementation, so a custom
  `ICqlOperators` implementation fails to compile until it is implemented (#2036).

## Fixes

- **CQL to ELM translation, code generator and runtime** — `ToChars(String)`, which reported "Could not resolve call
  to operator ToChars", now translates and evaluates per the CQL logical specification: a list with one string for
  each character, in order, so `ToChars('abc')` is `{ 'a', 'b', 'c' }`, `ToChars('')` is an empty list and
  `ToChars(null)` is null. A character is a Unicode code point, so a surrogate pair stays one string. This changes CQL
  evaluation results for those expressions, and `GeneratorToolVersion` is now 6.5.0.0; the output for every
  checked-in library is the same (#2036).
