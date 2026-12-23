## Potentially Breaking

- **CQL to ELM translation** — `in` without a precision no longer promotes the right operand to a one-element list to
  take an interval on the left as its element, which made the test true only when the two values were equal. A model
  value that converts to an interval, such as a FHIR `Period` or `Range`, on the left, with another such value or a
  choice with such an alternative on the right, as in `E.period in E.period` or `E.period in O.effective`, is now
  reported at translation time with the suggestion to write `included in`, as it already was with a precision. So is a
  System interval with a choice with an interval alternative on the right. A Period in a list of Periods, such as
  `E.period in { E.period }`, stays list membership, and so does a Period or an interval in `null`, which is false.
  ([#2280](https://github.com/FirelyTeam/firely-cql-sdk/issues/2280))
