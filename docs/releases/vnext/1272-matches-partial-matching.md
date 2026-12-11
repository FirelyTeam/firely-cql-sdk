## Potentially Breaking

- **Runtime** — `Matches` now uses single line mode, so `.` matches line breaks. Expressions using `.`
  may therefore return `true` where they previously returned `false`. (#1272)
