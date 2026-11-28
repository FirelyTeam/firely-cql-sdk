## New Public API

- **Runtime (`Hl7.Cql.Fhir`)** — New option `FhirCqlContextOptions.HoldConvertedDateTimeValues`, off by default, and
  the overload `FhirTypeConverter.Create(ModelInspector, TimeSpan?, bool holdConvertedDateTimeValues)` for a host
  that supplies its own converter. With the option, a FHIR `date`, `dateTime`, `instant` or `time` element holds the
  `CqlDate`, `CqlDateTime` or `CqlTime` converted from it, as an annotation on the element, and a later conversion of
  the same element returns that value instead of building it again. Conversion results are the same with and
  without the option; an element whose value or `time-precision` extension changed is converted again. Use it when
  the logic reads the same elements several times: an element that is converted once costs about 500 B of allocation
  more than without the option, every further conversion allocates nothing, and a converted element keeps its value
  for as long as the element lives (1,024 B for a `FhirDateTime` or `Instant` in UTC and about 1,180 B with another
  offset, 736 B for a `Time`, 472 B for a `Date` converted to `CqlDate`, 1,264 B for a `Date` converted to both
  `CqlDate` and `CqlDateTime`). Two conversions
  of one element return the same CQL value instance. Generated C# is unchanged. See
  [Caching strategies](../../caching-strategies.md#4-fhir-datetime-conversion-held-on-the-element).

## Performance

- **Runtime (`Hl7.Cql.Fhir`)** — Converting a FHIR `dateTime` or `time` element reads its `time-precision` extension
  without allocating: 88 B less per conversion, with or without the option above.
