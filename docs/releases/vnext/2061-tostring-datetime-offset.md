## Fixes

- **Runtime** — `ToString` of a DateTime now writes the format CQL §9.B gives for it,
  `YYYY-MM-DDThh:mm:ss.fff(+|-)hh:mm`, cut off at the precision of the value. A zero offset, which was written as `Z`,
  is now `+00:00`; this includes a DateTime written without an offset in an evaluation whose request offset is zero,
  such as `Now()` or `@2000-01-01T15:25:25.300`. A DateTime that `ToDateTime` read from a string, which was written
  as that string, now has the same format: `-00:00` and `+00` become `+00:00`, `-07` becomes `-07:00`, and a fraction
  of a second has three digits. This changes CQL evaluation results for those expressions. Other output of DateTime
  text, such as FHIR conversion, is unchanged. `GeneratorToolVersion` is unchanged (#2061).
