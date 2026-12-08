## Fixes

- **Date, DateTime and Time parsing** — a fractional second may have any number of digits, as the CQL grammar
  allows. Digits past the millisecond are truncated, quantizing to the millisecond per CQL §5, Timing Calculations:
  `@2017-12-21T02:00:00.1234` is 123 milliseconds. Before, a DateTime literal with more than three fractional
  digits, or a Time literal with four, failed to translate ("Unparseable date/time literal"), and `ToDateTime`,
  `ToTime`, `ConvertsToDateTime` and `ConvertsToTime` gave `null` or `false` for such a string. A Time with five or
  more fractional digits, such as `@T23:59:59.10000`, no longer reads the digits past the third as a timezone
  offset. This changes CQL evaluation results for those values. `GeneratorToolVersion` is unchanged (#2034).
