## Fixes

- **CQL to ELM translation** — in `starts during` / `ends during` (and `included in`), a FHIR `Period`, or another
  model value that converts implicitly to an interval, is converted (`FHIRHelpers.ToInterval`) before its start or end
  is taken, as the reference translator does. `E.period ends during "Measurement Period"` and
  `E.period starts during …` used to fail with `Could not resolve call to operator End with signature (FHIR.Period)`;
  they now translate to `In(End(FHIRHelpers.ToInterval(E.period)), "Measurement Period")`. The same holds for the
  `start` / `end` of `includes start` / `includes end`, and for the `starts` / `ends` / `start` / `end` keywords of
  `same … as`. A `Period` on the left of `during` or `included in` an interval is now an interval there too, so
  `H.period during E.period` is `IncludedIn`, not `In` of an interval as a point.
  ([#860](https://github.com/FirelyTeam/firely-cql-sdk/issues/860), [#2163](https://github.com/FirelyTeam/firely-cql-sdk/pull/2163))
