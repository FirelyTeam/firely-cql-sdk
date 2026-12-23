## Fixes

- **CQL to ELM translation** — Three translator messages are corrected. The error of a set method that does not
  resolve, such as `{1, 2}.exclude(Interval[1, 2])`, names the method as the author wrote it (`exclude(…)`, not
  `Except(…)`), as the warnings on set methods already did. The circular reference error names the definition
  referenced instead of a stray `a`. The error of a timing phrase with a precision that does not resolve, such as
  `1 before day of 'a'`, no longer lists the precision as a `String` argument but names it after the call: it reads
  `Before(Integer, String) with precision day`, not `Before(Integer, String, String)`.
  ([#2282](https://github.com/FirelyTeam/firely-cql-sdk/issues/2282))
