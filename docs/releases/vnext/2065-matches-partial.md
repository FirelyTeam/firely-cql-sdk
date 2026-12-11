## Potentially Breaking

- **Runtime** — `Matches` now uses partial matching, per CQL §9.B: the pattern succeeds when it matches any part of
  the string, and `^` and `$` anchor it to the whole string. Before, `^` was put in front of every pattern and `$`
  behind it, and the result was `true` only when that gave exactly one match, so `Matches('abc', 'b')` gave `false`
  and now gives `true`. For a pattern that must match the whole string, write `^(?:…)$`: the group keeps the anchors
  around an alternation, where `^A|B$` means "starts with A or ends with B". Also changed:
  - an alternation is no longer anchored one alternative at a time: `Matches('abz', 'a|z')` gave `false` (two
    matches) and now gives `true`;
  - an inline option at the start of the pattern, as in `(?i)b`, no longer ends up behind the added `^`, so
    `Matches('abc', '(?i)B')` gave `false` and now gives `true`;
  - an empty pattern matches every string, where it threw `IndexOutOfRangeException`;
  - a pattern that is only valid with the added anchors, such as `*` or a single `\`, now throws the regular
    expression parse error;
  - matching no longer depends on the current culture, so `Matches('I', '(?i)i')` is `true` under `tr-TR` too.

  `GeneratorToolVersion` is unchanged (#2065).
