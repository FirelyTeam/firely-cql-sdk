## Fixes

- **Code generator** — The minimum Long that ELM from the reference translator writes as a `Negate` over the literal
  `9223372036854775808` now compiles and is the minimum Long, alone and as an interval boundary. Compilation stopped
  with "Cannot convert CqlQuantity to Nullable<Int64>". `GeneratorToolVersion` is now 7.1.1.0; no checked-in library
  changes. ([#2462](https://github.com/FirelyTeam/firely-cql-sdk/pull/2462))
- **CQL to ELM translation** — The negation of a minimum Integer or Long literal stays a `Negate`, which gives null.
  `--2147483648` was translated to an Integer literal outside the range of the type, and `---2147483648` gave the
  minimum Integer instead of null; the same held for Long. A minimum literal with leading zeros, such as
  `-02147483648`, is no longer rejected. ([#2462](https://github.com/FirelyTeam/firely-cql-sdk/pull/2462))
