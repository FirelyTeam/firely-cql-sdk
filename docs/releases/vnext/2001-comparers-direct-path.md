## Performance

- **Runtime** — Comparing two `Integer`, `String`, `Date`, `DateTime` or `Code` values, or testing them for equality or
  equivalence, calls the comparer of that type directly instead of looking it up by run-time type on every call. This
  covers the comparison operators and every operator that compares through them, such as the interval and list
  operators. CQL evaluation results, the public API and generated C# are unchanged. (#2001)
