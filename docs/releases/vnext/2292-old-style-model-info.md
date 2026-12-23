## Fixes

- **CQL to ELM translation** — The `conversionInfo` entries of a model info that names its classes without a
  `namespace` attribute, either with the model prefix in the name (`name="FHIR.Quantity"`) or without it
  (`name="Quantity"`), as the FHIR model infos before 4.0.1 do, are now registered: a value of such a class is
  converted with the model's conversion function where a System type is expected. A class that declares no conversion
  of its own takes the conversion of its direct base class in the same model, whether or not the base class has an
  `identifier`, and a subclass that declares its own conversion to the same type keeps it instead of failing to load
  the model. ([#2292](https://github.com/FirelyTeam/firely-cql-sdk/issues/2292))
