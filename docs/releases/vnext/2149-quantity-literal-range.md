## Fixes

- **CQL to ELM translation** — a quantity whose value a .NET decimal cannot hold exactly, such as
  `123456789012345678901234567890.0 'mg'`, no longer throws `InvalidOperationException` and aborts the translation of
  the whole library. The quantity gets a located error instead, and the rest of the library translates. The limit is
  the one for Decimal literals: at most 28 digits after the decimal point, and at most `79228162514264337593543950335`
  with the decimal point left out. The Java translator accepts such a value, rounding it to a double. A value with 29
  or more digits after the decimal point used to be rounded silently; it is now the same error.

  This holds wherever a quantity is written: a quantity literal, either side of a ratio, the quantity in a `within`
  phrase, the quantity offset in a `before` or `after` phrase, and the `starting` value of an `aggregate` clause. A
  quantity offset used to get a different error, and its value was parsed with the current culture; it is now parsed
  independently of culture. The quantity of a `within` phrase now carries a `localId` and a `locator` in the ELM, as
  every other quantity does. The error is reported whatever `ValidateLiterals` says,
  since the value cannot be stored in the ELM. With `ValidateLiterals` on, the default, a quantity's value also gets the
  two warnings a Decimal literal gets: for more than 8 digits after the decimal point, and for a magnitude above the
  specification's maximum `99999999999999999999.99999999`, so CQL that translated cleanly can now carry warnings.
  ([#2009](https://github.com/FirelyTeam/firely-cql-sdk/issues/2009))
