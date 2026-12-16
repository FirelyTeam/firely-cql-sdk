## Fixes

- **CQL to ELM translation** — a Decimal literal with more than 8 digits after the decimal point, such as
  `0.123456789`, translates to a Decimal literal with the value as written, as in the Java translator. With
  `ValidateLiterals` on, which is the default, it gets a warning; it used to be an error. Trailing zeros after the
  decimal point do not count. The specification is not clear on this: the table of primitive types and their ranges in
  the developer's guide (Table 3-G) gives Decimal a step of 10^-8, while the type reference has implementations support
  at least 8 digits after the decimal point and possibly more. The upstream conformance cases `DecimalTenthStep`,
  `DecimalPosTenthStep` and `DecimalNegTenthStep` expect an error or rounding for `0.000000001`; this translator
  deliberately does neither.

  CQL that failed to translate now translates and evaluates, and the runtime evaluates such a value inconsistently:
  equality and comparison (`=`, `<`, `>`) use only the first 8 digits after the decimal point, while arithmetic,
  equivalence (`~`), `Round`, `Precision` and `ToString` use all of them, so `0.123456789 = 0.12345678` is true but
  `0.123456789 ~ 0.12345678` is false ([#2010](https://github.com/FirelyTeam/firely-cql-sdk/issues/2010)).

  A Decimal literal greater in magnitude than the specification's maximum `99999999999999999999.99999999` translates
  with a warning under `ValidateLiterals`, as the Java translator accepts it. Such a literal used to translate with no
  diagnostic when it had at most 28 digits in all, and was an error otherwise. The upstream conformance cases
  `Decimal10Pow28`, `DecimalPos10Pow28` and `DecimalNeg10Pow28` expect an error for
  `10000000000000000000000000000.00000000`, which used to be one; this translator deliberately gives a warning
  instead.

  The limit that remains is what a .NET decimal holds exactly: at most 28 digits after the decimal point, and at most
  `79228162514264337593543950335` with the decimal point left out. It used to be 28 digits in all, leading zeros
  included, which rejected literals a decimal holds. A literal beyond it is an error, although the Java translator
  accepts it.

  The value of a quantity has the same limit and warnings, and its error does not depend on `ValidateLiterals`, see
  [#2009](https://github.com/FirelyTeam/firely-cql-sdk/issues/2009). ([#1994](https://github.com/FirelyTeam/firely-cql-sdk/issues/1994))
