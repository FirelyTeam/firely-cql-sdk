library UncertaintyShapesTest version '1.0.0'

include UncertaintyShapesSharedTest version '1.0.0' called Shared

parameter "Threshold" Integer default 3

define "Duration": months between @2014-01-15 and @2014
define "Difference": difference in months between @2014-01-15 and @2014
define "Age": CalculateAgeInYearsAt(@2000, @2014-01-15)
define "Plain": 5

define "Sum of Two": "Duration" + 1
define "Negated": -"Duration"
define "Halved": "Duration" div 2
define "Remainder": "Duration" mod 2
define "Divided": "Duration" / 2
define "As Text": ToString("Duration")
define "Compared": "Duration" > 3
define "Threshold Used": "Threshold" + 1

define "If": if "Compared" then "Duration" else 1
define "Case": case when "Compared" then 1 when "Plain" = 5 then "Duration" else null end
define "Case With Uncertain Comparand": case "Duration" when 1 then 10 else 20 end
define "Coalesced": Coalesce("Plain", "Duration")
define "Coalesced List": Coalesce({ "Plain", "Duration" })
define "Choice": if "Compared" then "Duration" else 'none'
define "Choice As Integer": "Choice" as Integer
define "Choice As String": "Choice" as String
define "Null Test": "Duration" is null

define "Tuple": { range: "Duration", plain: "Plain", nested: { range: "Duration" } }
define "Tuple Uncertain Element": "Tuple".range
define "Tuple Plain Element": "Tuple".plain
define "Tuple Nested Element": "Tuple".nested.range

define "List": { "Plain", "Duration" }
define "List First": First("List")
define "List Item": "List"[0]
define "List Max": Max("List")
define "List Sum": Sum("List")
define "List Count": Count("List")
define "List Average": Avg("List")
define "List Distinct": distinct "List"
define "List Flattened": flatten { "List", { 1, 2 } }
define "List Union": "List" union { 7 }
define "List Tail": Tail("List")
define "List Single": singleton from "List"
define "Interval": Interval["Plain", "Duration"]
define "Interval Start": start of "Interval"

define "Query of Uncertain": "List" X where X > 1
define "Query Return": ({ 1, 2 }) X return X + "Duration"
define "Query Return Plain": "List" X return X > 1
define "Query Tuples": ({ 1, 2 }) X return { item: X, range: "Duration" }
define "Query Of Tuples": "Query Tuples" T return T.range
define "Query Of Tuples Plain": "Query Tuples" T return T.item
define "Query Let": ({ 1, 2 }) X let m: "Duration" + X return m
define "Query Let Unused": ({ 1, 2 }) X let m: "Duration" + X return X
define "Query Two Sources": from ({ 1, 2 }) A, "List" B
define "Query Two Sources Return": from ({ 1, 2 }) A, "List" B return A + B
define "Query With": ({ 1, 2 }) A with "List" B such that A = B
define "Query Singleton": ("Duration") D return D + 1
define "Query Sort By Element": "Query Tuples" T sort by range
define "Query Sort By Expression": "Query Tuples" T sort by (range + 1) desc
define "Aggregate": ({ 1, 2 }) X aggregate R starting 0: R + X + "Duration"
define "Aggregate Starting": ({ 1, 2 }) X aggregate R starting ("Duration"): R
define "Aggregate Plain": "List" X aggregate R starting 0: R + 1

define function "Own Add"(a Integer, b Integer): a + b
define function "Overloaded"(a Integer): a
define function "Overloaded"(a String): Length(a)

define "Call Uncertain": "Own Add"(1, "Duration")
define "Call Plain": "Own Add"(1, 2)
define "Call Overload Uncertain": "Overloaded"("Duration")
define "Call Overload Plain": "Overloaded"('a')

define "Shared Definition": Shared."Shared Months"
define "Shared Plain Definition": Shared."Shared Plain"
define "Shared Call Uncertain": Shared."Add One"("Duration")
define "Shared Call Plain": Shared."Add One"(1)
define "Shared Call Boolean": Shared."Is Long"("Duration")
define "Shared Call Tuple": Shared."Pair"("Duration")
define "Shared Call List": Shared."First Of"("List")
define "Shared Call Own": Shared."Own Months"(@2014-01-15)
define "Shared Call Text": Shared."Text Length"('a')
