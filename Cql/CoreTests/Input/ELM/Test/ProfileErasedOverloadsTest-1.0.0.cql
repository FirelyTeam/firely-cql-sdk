/*
The CQL behind ProfileErasedOverloadsTest-1.0.0.json: the isCommunity and isDischarge functions of QICoreCommon
2.0.000, with the library declarations they use. The JSON is QICoreCommon's ELM from the Java translator, cut down to
these functions; its line numbers, locators and annotations are QICoreCommon's.

MedicationRequest and MedicationNotRequested are QICore profiles of the FHIR MedicationRequest. The ELM types both
operands as {http://hl7.org/fhir}MedicationRequest, so each pair has the same signature and the same body.
*/
library ProfileErasedOverloadsTest version '1.0.0'

using QICore version '4.1.1'

include FHIRHelpers version '4.0.1'

codesystem "MedicationRequestCategory": 'http://terminology.hl7.org/CodeSystem/medicationrequest-category'

code "Community": 'community' from "MedicationRequestCategory" display 'Community'
code "Discharge": 'discharge' from "MedicationRequestCategory" display 'Discharge'

context Patient

define fluent function isCommunity(medicationRequest MedicationRequest):
  exists (medicationRequest.category C
    where C ~ Community
  )

define fluent function isCommunity(medicationRequest MedicationNotRequested):
  exists (medicationRequest.category C
    where C ~ Community
  )

define fluent function isDischarge(medicationRequest MedicationRequest):
  exists (medicationRequest.category C
    where C ~ Discharge
  )

define fluent function isDischarge(medicationRequest MedicationNotRequested):
  exists (medicationRequest.category C
    where C ~ Discharge
  )
