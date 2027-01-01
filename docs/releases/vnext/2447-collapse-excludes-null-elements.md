## Potentially Breaking

- **Runtime** — `collapse` leaves null elements of its source out of the result, as the specification says: "If the
  list of intervals contains nulls, they will be excluded from the resulting list." `collapse { Interval[1, 5], null }`
  gave `{ null, Interval[1, 5] }` and now gives `{ Interval[1, 5] }`; a list of only nulls gives the empty list. A
  count over a collapsed list that held nulls is lower than before. An interval with a null boundary is not a null
  and collapses as before
  ([#2447](https://github.com/FirelyTeam/firely-cql-sdk/pull/2447),
  [#1476](https://github.com/FirelyTeam/firely-cql-sdk/issues/1476)).
