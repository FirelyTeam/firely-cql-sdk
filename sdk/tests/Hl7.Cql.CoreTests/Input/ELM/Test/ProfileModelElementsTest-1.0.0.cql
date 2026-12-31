// Source for ProfileModelElementsTest-1.0.0.json. The checked-in ELM is plain translator output:
// the cql-to-elm CLI as tools/CqlTooling/CqlTooling.Targets.xml invokes it (-locators true
// -result-types true -signatures All, with the FHIRHelpers.cql of
// Input/LibrarySets/dqm-content-qicore-2025/Cql alongside this file), pretty-printed the way that
// targets file does. No project regenerates Input/ELM/Test automatically.
//
// Each definition reads an element the QICore model declares otherwise than the FHIR model does:
// Coverage.payor, which QICore constrains to one occurrence; Patient.telecom and Patient.address,
// which have a type of their own, named after the element; and the status of a vital signs
// profile, whose type Status shares its name with a type of the FHIR model.

library ProfileModelElementsTest version '1.0.0'

using QICore version '6.0.0'

include FHIRHelpers version '4.4.000' called FHIRHelpers

context Patient

define "Coverage Payors":
  [Coverage] C
    return C.payor

define "Coverage Tuples":
  [Coverage] C
    return { id: C.id, payor: C.payor }

define "Patient Tuples":
  [Patient] P
    return { telecom: P.telecom, address: P.address }

define "Vital Signs Tuples":
  [USCoreVitalSignsProfile] O
    return { id: O.id, status: O.status }

define "Final Vital Signs":
  [USCoreVitalSignsProfile] O
    where O.status = 'final'

define "Vital Signs Statuses":
  [USCoreVitalSignsProfile] O
    return O.status

define "Vital Signs Cast Statuses":
  [USCoreVitalSignsProfile] O
    return (O.status as Status)

define "Coverage Or Patient Payors":
  ([Coverage] union [Patient]) R
    return R.payor
