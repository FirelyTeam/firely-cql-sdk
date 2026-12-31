// Source for ProfileAndFhirModelElementsTest-1.0.0.json, translated as ProfileModelElementsTest-1.0.0.cql
// describes.
//
// The library uses the FHIR model beside a profile model. Both declare a type Status at the same
// URL, and the ELM does not say which of them a name is from.

library ProfileAndFhirModelElementsTest version '1.0.0'

using FHIR version '4.0.1'
using QICore version '6.0.0'

include FHIRHelpers version '4.4.000' called FHIRHelpers

context Patient

define "Verification Statuses":
  [FHIR.VerificationResult] V
    return V.status

define "Verification Status Codes":
  [FHIR.VerificationResult] V
    return V.status.value
