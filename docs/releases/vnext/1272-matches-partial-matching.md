## Potentially Breaking

- **Runtime** — `Matches` now uses partial matching, as CQL §9 requires. It no longer anchors the pattern
  to the whole string; use `^` and `$` in the pattern to match the entire string. Expressions that relied
  on implicit anchoring may now return `true`. Patterns also run in single line mode, so `.` matches line breaks.
  (#1272)
