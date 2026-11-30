## Fixes

- **CQL to ELM translation** — a Decimal literal with more than 8 digits after the decimal point, such as
  `0.123456789`, translates to a Decimal literal with the value as written, as in the Java translator. It used to be
  an error whenever `ValidateLiterals` was on, which is the default. The specification's 8 digits of scale are a
  minimum an implementation supports, not a limit on literals. A literal of more than 28 digits in total is still an
  error. Evaluation is unchanged: the runtime still compares Decimal values on their first 8 digits after the decimal
  point. (#1994)
