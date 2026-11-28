## Performance

- **Runtime (`Hl7.Cql.Fhir`)** — A FHIR `date`, `dateTime`, `instant` or `time` element holds the `CqlDate`,
  `CqlDateTime` or `CqlTime` converted from it, as an annotation on the element, and a later conversion of the same
  element returns that value. An element whose value or `time-precision` extension changed is converted again, so
  conversion results are the same as before. Two things are different for a host: two conversions of one element
  return the same CQL value instance, and a converted element keeps about 0.5 KB (`Date`) to 1 KB (`FhirDateTime`)
  for as long as the element lives. No public API change, and generated C# is unchanged. See
  [Caching strategies](../../caching-strategies.md#4-fhir-datetime-conversion-held-on-the-element).
