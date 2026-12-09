## Potentially Breaking

- **Runtime** — `Matches` now uses partial matching, per CQL §9.B: the pattern succeeds when it matches any part of
  the string, and `^` and `$` anchor it to the whole string. Before, every pattern was anchored, so
  `Matches('abc', 'b')` gave `false` and now gives `true`. Add `^` and `$` to a pattern that must match the whole
  string. `GeneratorToolVersion` is unchanged (#2065).
