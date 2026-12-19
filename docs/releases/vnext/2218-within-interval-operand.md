## Fixes

- **CQL to ELM translation** — `A within Q of B` with an interval `A` and no `starts` or `ends`, such as
  `IvA within 3 days of IvB`, `IvA within 3 days of end IvB` or a FHIR `Period` within an interval, is now translated as `IncludedIn(A, Interval[...])`:
  `A` lies wholly inside the widened interval. It used to be translated as `In(A, Interval[...])`, which the ELM-to-C#
  backend could not compile. `properly` opens the widened interval, as it does for a point, and the
  `and B is not null` guard of a point `B` is kept. The reference translator writes list membership
  `In(A, ToList(Interval[...]))` instead, which is true only when `A` equals the widened interval; the spec does not
  define this form, and no published library in the corpora uses it.
  ([#2218](https://github.com/FirelyTeam/firely-cql-sdk/issues/2218))
