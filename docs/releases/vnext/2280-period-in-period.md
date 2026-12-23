## Potentially Breaking

- **CQL to ELM translation** — `in` without a precision no longer takes an interval on the left as the element of a
  right operand promoted to a one-element list, which made the test true only when the two values were equal. A model
  value that converts to an interval, such as a FHIR `Period` or `Range`, on the left, with another such value or a
  choice with such an alternative on the right, as in `E.period in E.period` or `E.period in O.effective`, is now
  reported at translation time with the suggestion to write `included in`, as it already was with a precision. So is a
  System interval with a choice with an interval alternative on the right. A list of Periods or of intervals on the
  left, which `in` would demote to its element, as in `{ E.period } in E.period`, is reported too. A Period in a list
  of Periods, such as `E.period in { E.period }`, stays list membership, and so does a Period or an interval in
  `null`, which is false. A choice on the left, or a list of choices, is tracked in
  [#2281](https://github.com/FirelyTeam/firely-cql-sdk/issues/2281).
  ([#2280](https://github.com/FirelyTeam/firely-cql-sdk/issues/2280))
