## Performance

- **Runtime (`Hl7.Cql.Fhir`)** — `FhirCqlContext.ForBundle` and `FhirCqlContext.WithDataSource` take the comparers of a
  context from a shared instance instead of building them for every context. Contexts whose options have no
  `MetricService` share one instance per `ResourceIdComparer` instance and `CodeInOperatorType`. The instance is
  found by reference: a host that creates a new comparer for every context, for example with
  `StringComparer.Create(...)`, shares nothing, so keep the comparer. Contexts whose options have a `MetricService`
  share one instance per `FhirCqlContextOptions` object, so keep that object and pass it to every context. In the
  benchmark `FhirCqlContextCreationBenchmarks`, creating a context over a small bundle went from about 21 µs and
  54 KB to about 1.7 µs and 5.5 KB. `MinValue<CqlQuantity?>()` and `MaxValue<CqlQuantity?>()` return the same
  `CqlQuantity` object to every context. No public API changes, and CQL evaluation results are the same. (#1999)
