## Performance

- **Runtime (`Hl7.Cql.Fhir`)** — A FHIR `date`, `dateTime`, `instant` or `time` element holds the `CqlDate`,
  `CqlDateTime` or `CqlTime` converted from it, as an annotation on the element, and a later conversion of the same
  element returns that value. An element whose value or `time-precision` extension changed is converted again, so
  conversion results are the same as before. Two things are different for a host: two conversions of one element
  return the same CQL value instance, and a converted element keeps that value for as long as the element lives:
  1,024 B for a `FhirDateTime` or `Instant`, 736 B for a `Time`, 472 B for a `Date` converted to `CqlDate`, and
  1,260 B for a `Date` converted to both `CqlDate` and `CqlDateTime`. An element that is converted once costs about
  500 B of allocation more than before; every further conversion allocates nothing. No public API change, and
  generated C# is unchanged. See
  [Caching strategies](../../caching-strategies.md#4-fhir-datetime-conversion-held-on-the-element).
