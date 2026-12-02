## Fixes

- **CQL to ELM translation** — a Decimal literal with more than 8 digits after the decimal point, such as
  `0.123456789`, translates to a Decimal literal with the value as written, as in the Java translator. With
  `ValidateLiterals` on, which is the default, it gets a warning; it used to be an error. The specification is not
  clear on this: the literal table in the developer's guide gives Decimal literals a step of 10^-8, while the type
  reference has implementations support at least 8 digits after the decimal point and possibly more. The upstream
  conformance cases `DecimalTenthStep`, `DecimalPosTenthStep` and `DecimalNegTenthStep` expect an error or rounding
  for `0.000000001`; this translator deliberately does neither. CQL that failed to translate now translates and
  evaluates, and the runtime evaluates such a value inconsistently: equality and comparison (`=`, `<`, `>`) use only
  the first 8 digits after the decimal point, while arithmetic, equivalence (`~`), `Round`, `Precision` and
  `ToString` use all of them, so `0.123456789 = 0.12345678` is true but `0.123456789 ~ 0.12345678` is false.

  The 28-digit limit now counts significant digits, so leading zeros no longer count, and a literal may have up to 28
  digits after the decimal point. A literal beyond either limit is still an error, because a .NET decimal cannot hold
  it, although the Java translator accepts it. (#1994)
