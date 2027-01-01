## Potentially Breaking

- **CQL to ELM translation** — The private functions of an included library are not candidates for a call from another
  library where a function the call can reach applies. `1.hidden()` beside a private `hidden(Integer)` and a public
  `hidden(Decimal)` of an include calls `hidden(Decimal)`; it was reported as "marked private". The same holds for a
  qualified call, for a call on the sorted element in `sort by`, and for a private fluent function in an earlier include
  beside a public one in a later include. A private function is still reported where no other function applies. The
  Java translator reports these calls as errors. CQL that translated before is not affected.
  ([#2453](https://github.com/FirelyTeam/firely-cql-sdk/pull/2453),
  [#2452](https://github.com/FirelyTeam/firely-cql-sdk/issues/2452))
