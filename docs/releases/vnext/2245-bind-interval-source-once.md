## Performance

- **CQL to ELM translation** — An interval that is not an interval selector (a function call, a parameter, an
  expression reference, an `if`, …) and is converted to another point type, for example an `Interval<Integer>`
  passed where an `Interval<Decimal>` is expected, is now evaluated once. The translator binds it as the single
  source of a query whose `return` reads its `low`, `high`, `lowClosed` and `highClosed` and yields null for a null
  interval; before, it repeated the expression for every boundary and for the null check, so it was evaluated up to
  five times. Results do not change. The query's alias is `$interval`; a backend configured not to allow an alias to
  be redefined (`AllowScopeRedefinition = false`) refuses such a conversion inside a query alias, `with`/`without` alias or `let` named `interval`, which it used to
  accept. A source
  that is a plain reference (a parameter, an expression reference) was cheap to repeat, and now costs the small
  overhead of the query instead. The ELM departs here from the reference translator, which repeats the expression
  (and writes no null check). ELM must be regenerated to get the single evaluation.
  ([#2245](https://github.com/FirelyTeam/firely-cql-sdk/issues/2245))
