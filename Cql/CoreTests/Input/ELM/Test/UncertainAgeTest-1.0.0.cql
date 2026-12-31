library UncertainAgeTest version '1.0.0'

using FHIR version '4.0.1'

include FHIRHelpers version '4.0.1' called FHIRHelpers

context Patient

define "Age": AgeInYears()
define "Age In Months": AgeInMonths()
define "Age At Date": AgeInYearsAt(@2027-03-01)
define "Age At DateTime": AgeInYearsAt(@2027-03-01T00:00:00.000)
define "Age At DateTime Next Day": AgeInYearsAt(@2027-03-02T00:00:00.000)
define "Age At Date Of DateTime": AgeInYearsAt(date from @2027-03-01T00:00:00.000)
define "Age In Days At": AgeInDaysAt(@2009-03-11)
define "Is Adult At Date": AgeInYearsAt(@2027-03-01) >= 18
define "Is Adult At DateTime": AgeInYearsAt(@2027-03-01T00:00:00.000) >= 18
define "Is Teenager At DateTime": AgeInYearsAt(@2027-03-01T00:00:00.000) in Interval[13, 18]
define "Ages": { "Age At Date", "Age At DateTime", 3 }
define "Ages Tuple": Tuple { exact: "Age At Date", uncertain: "Age At DateTime" }
