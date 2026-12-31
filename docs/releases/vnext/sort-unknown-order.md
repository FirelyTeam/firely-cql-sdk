## Fixes

- **Runtime** — `sort` no longer throws `InvalidOperationException` or `ArgumentException` ("Unable to sort because the
  IComparer.Compare() method returns inconsistent results") for a list with values whose comparison is unknown, such as
  dates of different precision. It could happen from 17 elements on.
  - **Results that change:** two dates or times that agree as far as both go now always sort the less precise one first,
    so `{ @2012-01, @2012 } X sort asc` is `{ @2012, @2012-01 }` whatever the order of the source. The order used to
    depend on that of the source, and on the length of the list. Two values that have no order at all, such as
    quantities of different dimensions, keep the order of the source where they are next to each other. The order of a
    list whose elements all compare with one another does not change.

  ([#132](https://github.com/FirelyTeam/firely-cql-sdk/issues/132))
