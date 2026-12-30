## Fixes

- **Code generator** — A library on a profile model (QICore, USCore) now compiles when it reads an element that the
  profile model declares otherwise than the FHIR model. A repeating element that the profile constrains to one
  occurrence, such as `Coverage.payor`, is read as that occurrence, also when the source is a choice of resource
  types; an instance with more than one gives the error of a singleton from a longer list. `Patient.telecom` and
  `Patient.address`, which the QICore model gives a type of their own, are read as contact points and addresses.
  The `status` of a vital signs profile, whose type `Status` shares its name with a type of the FHIR model, is its
  code, also as a tuple element or the target of a cast. In a library that uses the FHIR model beside a profile
  model, `Status` stays the FHIR model's type. Such a read failed the build of its library before, with
  `Cannot convert List<ResourceReference> to ResourceReference`,
  `Cannot resolve type for typeSpecifier {http://hl7.org/fhir}Patient.Telecom` or
  `Tuple element status: … is not assignable to …`, so the two data extraction libraries of dqm-content-qicore-2025
  were left out of a package. The C# generated for libraries that compiled before does not change.
  `GeneratorToolVersion` is now 6.6.4.0
  ([#2366](https://github.com/FirelyTeam/firely-cql-sdk/pull/2366),
  [#2365](https://github.com/FirelyTeam/firely-cql-sdk/issues/2365)).
