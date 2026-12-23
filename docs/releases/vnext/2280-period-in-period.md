## Potentially Breaking

- **CQL to ELM translation** — A model value that converts to an interval, such as a FHIR `Period` or `Range`, on the
  left of `in` without a precision, with another such value on the right, as in `E.period in E.period`, is reported
  at translation time with the suggestion to write `included in`, as it already was with a precision and as a System
  interval is. It used to translate silently as membership of the right operand promoted to a one-element list, which
  is true only when the two values are equal. A Period in a list of Periods, such as `E.period in { E.period }`, stays
  list membership, and so does a Period or an interval in `null`, which is false.
  ([#2280](https://github.com/FirelyTeam/firely-cql-sdk/issues/2280))
