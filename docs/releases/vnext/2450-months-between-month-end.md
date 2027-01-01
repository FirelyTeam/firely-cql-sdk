## Potentially Breaking

- **Runtime** — `months between`, `AgeInMonths`, `CalculateAgeInMonths` and `CalculateAgeInMonthsAt` count a month
  that ends on the last day of a shorter month. A month that starts on a day the ending month does not have ends on
  the last day of that month, at the time of day of the start, where it used to end on the first day of the month
  after it: `months between @2024-01-31 and @2024-02-29` is 1 and was 0, and `months between @2012-02-29 and
  @2013-02-28` is 12 and was 11. Counted back, the result is the negative of the count forwards: `months between
  @2024-02-29 and @2024-01-31` is -1 and was 0. This is the definition of CQL 2.0.0 (Appendix H, "Calculating Duration
  in Months"), which the conformance suite applies to CQL 1.5.3 as well; `years between` already followed it.
  ([#2450](https://github.com/FirelyTeam/firely-cql-sdk/pull/2450))
