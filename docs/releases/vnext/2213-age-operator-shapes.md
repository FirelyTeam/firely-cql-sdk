## Fixes

- **CQL to ELM translation** — `AgeInWeeks()` and `AgeInDays()` read the patient's birth date as a `DateTime` and count
  to `Now()`, as the specification says of every precision below Month: the ELM is
  `CalculateAge(ToDateTime(birthDate))`, as the reference translator writes it. Before, they read a `Date` birth date
  and counted to `Today()`. The result now depends on the time and offset of the evaluation's `Now()`, as
  `AgeInHours()` already did: the runtime's `ToDateTime` of a `Date` counts it at offset +00:00, where the
  specification takes the offset of the evaluation request, so with a `Now()` at another offset the age can be one day
  off from what the specification gives.
  `AgeInHoursAt`, `AgeInMinutesAt`, `AgeInSecondsAt` and `CalculateAgeInHours…` with a `Date` argument
  still convert it to a `DateTime`, where the reference translator writes `CalculateAgeAt(Date, Date)` with a precision
  below Day, which the ELM specification does not allow.
  ([#2213](https://github.com/FirelyTeam/firely-cql-sdk/issues/2213))
