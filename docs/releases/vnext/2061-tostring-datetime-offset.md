## Fixes

- **Runtime** — `ToString` of a DateTime with a zero offset, which wrote the offset as `Z`, now writes `+00:00`, per
  the format CQL §9.B gives for a DateTime, `YYYY-MM-DDThh:mm:ss.fff(+|-)hh:mm`. This changes CQL evaluation results
  for those expressions. Other output of DateTime text, such as FHIR conversion, is unchanged. `GeneratorToolVersion` is
  unchanged (#2061).
