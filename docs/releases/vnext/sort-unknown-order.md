## Fixes

- **Runtime** — `sort` no longer throws `InvalidOperationException` or `ArgumentException` ("Unable to sort because the
  IComparer.Compare() method returns inconsistent results") for a list with values that have no order, such as
  quantities of different dimensions. It could happen from 17 elements on. Two such values keep the order of the source
  where they are next to each other.
  ([#132](https://github.com/FirelyTeam/firely-cql-sdk/issues/132))
