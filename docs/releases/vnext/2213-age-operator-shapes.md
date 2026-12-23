## Fixes

- **CQL to ELM translation** — `AgeInWeeks()` and `AgeInDays()` read the patient's birth date as a `DateTime` and count
  to `Now()`, as the specification says of every precision below Month: the ELM is
  `CalculateAge(ToDateTime(birthDate))`, as the reference translator writes it. Before, they read a `Date` birth date
  and counted to `Today()`. With `ToDateTime` of a `Date` at the offset of the evaluation request
  ([#2259](https://github.com/FirelyTeam/firely-cql-sdk/issues/2259)), the age in days and weeks is the same as before
  at any offset. `AgeInHoursAt`, `AgeInMinutesAt`, `AgeInSecondsAt` and `CalculateAgeInHours…` with a `Date` argument
  still convert it to a `DateTime`, where the reference translator writes `CalculateAgeAt(Date, Date)` with a precision
  below Day, which the ELM specification does not allow.
  ([#2213](https://github.com/FirelyTeam/firely-cql-sdk/issues/2213))
