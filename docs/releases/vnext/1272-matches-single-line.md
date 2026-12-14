## Potentially Breaking

- **Runtime** — `Matches`, `ReplaceMatches` and `SplitOnMatches` now use single line mode, per CQL §9.B, so `.`
  also matches a line break. Results can change in either direction: `Matches('a\nb', 'a.b')` gave `false` and now
  gives `true`, while `Matches('a\nfoo', '^(?!.*foo)')` gave `true` and now gives `false`. Likewise
  `ReplaceMatches('a\nb', 'a.b', 'x')` now gives `'x'`, and `SplitOnMatches('xa\nby', 'a.b')` now gives
  `{'x', 'y'}`. A pattern that needs the old behavior can start with `(?-s)`: `Matches('a\nb', '(?-s)a.b')` is
  `false`.

  `GeneratorToolVersion` is unchanged (#1272).
