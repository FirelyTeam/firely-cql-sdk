## Potentially Breaking

- **Runtime** — a tuple or a list that holds a value not known to equal itself is no longer equal to an identical one,
  or to itself. Such a value is an interval with an unknown boundary, such as `Interval[1, null)`, a ratio with a null
  part, or an uncertainty of more than one value, such as `days between DateTime(2014, 1, 15) and DateTime(2014, 2)`
  ([#2421](https://github.com/FirelyTeam/firely-cql-sdk/pull/2421)). The equality of two of them is `null`, and so is that of two tuples or lists that hold them:
  `Tuple { a: Interval[1, null) } = Tuple { a: Interval[1, null) }` and `{ X } = { X }`, with one `X` that is such a
  value, are `null`, where they used to be `true`.
  - `distinct`, `union`, `intersect`, `except`, `in`, `contains`, `includes`, `IndexOf`, `Mode` and the implicit
    `distinct` of a query's `return` follow that equality. For example, `return Tuple { period: E.period }` keeps two
    results with the same start and an unknown end, where it used to keep one. The same goes when both are one and the same
    value, such as `distinct { X, X }`. A measure that counts such results can give another count. A `count` or a
    `distinct` on what identifies the result, such as an id, is not affected.
  - An interval with known boundaries (`Interval[1, 5)`, `Interval[1, null]`), an uncertainty of one value, a null element
    (`Tuple { a: null } = Tuple { a: null }`) and equivalence (`~`) give the same results as before.
  - Neither the ELM nor the generated C# changes. Because CQL evaluation results change, this forces at least a MESO
    version bump ([docs/versioning.md](../../versioning.md))
  ([#2429](https://github.com/FirelyTeam/firely-cql-sdk/pull/2429)).
