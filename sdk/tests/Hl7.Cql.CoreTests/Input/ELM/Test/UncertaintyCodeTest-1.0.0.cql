library UncertaintyCodeTest version '1.0.0'

include UncertaintyCodeSharedTest version '1.0.0' called Shared

define "Wide": if 1 = 1 then days between DateTime(2014, 1, 15) and DateTime(2014, 2) else 'none'
define "Exact": if 1 = 1 then days between @2014-01-01 and @2014-01-06 else 'none'
define "Text": if 1 = 2 then days between @2014-01-01 and @2014-01-06 else 'abc'

// Uses a definition that comes later in the library
define "Forward": "W" + 1

define "W": "Wide" as Integer
define "E": "Exact" as Integer
define "L": { "W", "E", null }

// Arithmetic
define "Add": "W" + 1
define "Subtract": 100 - "W"
define "Multiply": "W" * 2
define "Truncated Divide": "W" div 4
define "Truncated Divide By Wide": 100 div ("W" - 20)
define "Negate": -"W"
define "Abs": Abs("W" - 20)
define "Sum": Sum({ "W", 1, 2 })
define "Modulo": "W" mod 5
define "Modulo Exact": "E" mod 3
define "Divide": "W" / 2
define "Divide Exact": "E" / 2
define "Power": "W" ^ 2
define "Power Exact": "E" ^ 2
define "Log": Log("W", 10)
define "Ln": Ln("W")
define "Exp": Exp("W")
define "Successor": successor of "W"
define "Successor Exact": successor of "E"
define "Predecessor Exact": predecessor of "E"
define "Ceiling": Ceiling("W")
define "Ceiling Exact": Ceiling("E")
define "Floor Exact": Floor("E")
define "Truncate Exact": Truncate("E")
define "Round": Round(1.2345, "W")
define "Round Exact": Round(1.2345678, "E")
define "Round Operand": Round("W")
define "Low Boundary": LowBoundary(1.587, "W")
define "Low Boundary Exact": LowBoundary(1.587, "E")

// Comparison
define "Greater": "W" > 15
define "Greater Unknown": "W" > 20
define "Greater False": "W" > 50
define "Greater Or Equal": "W" >= 16
define "Less": "W" < 16
define "Less Or Equal": "W" <= 44
define "Greater Decimal": "W" > 1.5
define "Equal": "W" = 20
define "Equal False": "W" = 50
define "Equal Exact": "E" = 5
define "Not Equal": "W" != 20
define "Not Equal True": "W" != 50
define "Equivalent": "W" ~ 20
define "Equivalent Exact": "E" ~ 5
define "Between": "W" between 10 and 50
define "Between Unknown": "W" between 20 and 50
define "Lists Equal": { "E", 2 } = { 5, 2 }
define "Lists Equal Wide": { "W", 2 } = { 20, 2 }
define "Lists Equivalent": { "E", 2 } ~ { 5, 2 }
define "Lists Equivalent Wide": { "W", 2 } ~ { 20, 2 }
define "Tuples Equal": { a: "E", b: 2 } = { a: 5, b: 2 }
define "Tuples Equal Wide": { a: "W", b: 2 } = { a: 20, b: 2 }

// Membership and inclusion
define "In Interval": "W" in Interval[10, 50]
define "In Interval Unknown": "W" in Interval[20, 50]
define "Interval Contains": Interval[10, 50] contains "W"
define "Interval Includes": Interval[20, 50] includes "W"
define "Included In Interval": "W" included in Interval[50, 60]
define "Properly In Interval": "W" properly included in Interval[10, 50]
define "Properly In Interval Exact": "E" properly included in Interval[1, 10]
define "In List": "W" in { 20, 1 }
define "In List Exact": "E" in { 5, 1 }
define "List Contains": { 5, 1 } contains "E"
define "List Contains Wide": { "W", 1 } contains 1
define "List Includes": { "E", 1 } includes { 5 }
define "List Included In": { 5 } included in { "E", 1 }
define "List Includes Element": { "E", 1 } includes 5
define "List Properly Includes": { "E", 1 } properly includes { 5 }
define "List Properly Included In": { 5 } properly included in { "E", 1 }
define "List Properly Contains": { "E", 1 } properly includes 5

// Null and type tests
define "Is Null": "W" is null
define "Is Not Null": "W" is not null
define "Coalesce": Coalesce(null as Integer, "W", 1)
define "Coalesce Plain First": Coalesce(1, "W")
define "Coalesce List": Coalesce({ null, "W", 1 })
define "Is Integer": "W" is Integer
define "Is String": "W" is String
define "Is Interval": "W" is Interval<Integer>
define "Choice Is Integer": "Wide" is Integer
define "Choice Is String": "Wide" is String
define "Text Is Integer": "Text" is Integer
define "Choice As String": "Wide" as String
define "Text As Integer": "Text" as Integer
define "Cast Wide": cast "Wide" as Integer
define "Cast Exact": cast "Exact" as Integer
define "Cast Text": cast "Text" as Integer
define "Cast Wide As String": cast "Wide" as String

// Conditionals
define "If Then": if "E" = 5 then "W" else 1
define "If Else": if "E" = 6 then "W" else 1
define "If Null": if "E" = 5 then null else "W"
define "Case": case when "E" = 6 then 1 when "E" = 5 then "W" else null end
define "Case Comparand": case "W" when 50 then 'fifty' when 20 then 'twenty' else 'other' end
define "Case Comparand Exact": case "E" when 5 then 'five' else 'other' end
define "Case Of Type": case when "Wide" is String then Length("Wide" as String) when "Wide" is Integer then "Wide" as Integer else null end
define "If Of Type": if "Wide" is Integer then ("Wide" as Integer) + 1 else 0

// Choices
define "Choice": if "E" = 5 then "W" else 'none'
define "Choice Round Trip": ("Choice" as Integer) + 1
define "Choice Exact": if "E" = 5 then "E" else 'none'
define "Choice Of List": if "E" = 5 then { "W", 1 } else 'none'
define "Choice Of List Is List": "Choice Of List" is List<Integer>
define "Choice Of List As List": "Choice Of List" as List<Integer>
define "Choice Of Tuple": if "E" = 5 then { a: "W", b: 'x' } else 'none'
define "Choice Of Tuple As Tuple": ("Choice Of Tuple" as Tuple { a Integer, b String }).a
define "Choice List": List<Choice<Integer, String>>{ "W", 'x', 3 }
define "Choice List Integers": "Choice List" X where X is Integer return X as Integer

// Conversion
define "To Decimal": convert "W" to Decimal
define "To Decimal Exact": convert "E" to Decimal
define "To Long": convert "W" to Long
define "To Quantity": ToQuantity("W")
define "To Quantity Exact": ToQuantity("E")
define "To String": ToString("W")
define "To String Exact": ToString("E")
define "To Boolean": ToBoolean("W")
define "Converts To String": ConvertsToString("W")
define "Concatenate": 'days: ' & ToString("W")

// Null has a meaning for these operands
define "Substring": Substring('abcdefghij', 1, "W")
define "Substring Exact": Substring('abcdefghij', 1, "E")
define "Date": Date(2014, "W", 1)
define "Date Exact": Date(2014, "E", 1)
define "Time": Time("W", 1)
define "Time Exact": Time("E", 1)
define "DateTime": DateTime(2014, 1, 1, "W")
define "DateTime Exact": DateTime(2014, 1, 1, "E")
define "Interval": Interval["W", 100]
define "Interval Exact": Interval["E", 100]
define "Interval Of Decimal": Interval["W", 100.0]
define "Interval Of Decimal Exact": Interval["E", 100.0]
define "Slice": Skip({ 1, 2, 3 }, "W")
define "Slice Exact": Take({ 1, 2, 3, 4, 5, 6 }, "E")

// Lists
define "First": First("L")
define "Last": Last({ 1, "W" })
define "Indexer": "L"[1]
define "Indexer Wide": { 1, 2 }["W"]
define "Index Of": IndexOf("L", 5)
define "Exists": exists "L"
define "Count": Count("L")
define "Distinct": distinct { "E", 5, "W", "W" }
define "Flatten": flatten { { "W" }, { 1 } }
define "Singleton": singleton from { "W" }
define "Union": { "W" } union { 1 }
define "Intersect": { "E", 1 } intersect { 5, 2 }
define "Except": { "E", 1 } except { 5 }
define "Tail": Tail({ 1, "W" })

// Aggregates
define "Min": Min({ "W", 1 })
define "Min Undetermined": Min({ "W", 20 })
define "Max": Max({ "W", 100 })
define "Avg": Avg({ "W", 1 })
define "Avg Exact": Avg({ "E", 1 })
define "Median": Median({ "W", 1, 2 })
define "Median Exact": Median({ "E", 1, 2 })
define "Mode": Mode({ "W", 1, 1 })
define "Mode Exact": Mode({ "E", 5, 1 })
define "Product": Product({ "W", 2 })
define "Product Exact": Product({ "E", 2 })
define "StdDev": StdDev({ "W", 1, 2 })
define "PopulationStdDev": PopulationStdDev({ "W", 1, 2 })
define "Variance": Variance({ "W", 1, 2 })
define "PopulationVariance": PopulationVariance({ "W", 1, 2 })
define "Geometric Mean": GeometricMean({ "W", 1, 2 })

// Tuples
define "Tuple": { a: "W", b: 1, c: { d: "W" } }
define "Tuple Element": "Tuple".a
define "Tuple Nested Element": "Tuple".c.d
define "Tuple Null Element": ((null as Tuple { a Integer })).a

// Queries
define "Query Where": "L" X where X > 10
define "Query Return": ({ 1, 2 }) X return X + "W"
define "Query Return Plain": "L" X return X > 10
define "Query Let": ({ 1, 2 }) X let m: "W" * X return m
define "Query Two Sources": from ({ 1, 2 }) A, ({ "W" }) B return A + B
define "Query Two Sources Tuple": from ({ 1 }) A, ({ "W" }) B
define "Query With": ({ 5, 6 }) A with ({ "E" }) B such that A = B
define "Query Singleton": ("W") D return D + 1
define "Query Sort": ({ 3, 1 }) X return X * "E" sort asc
define "Query Sort By Element": ({ 3, 1 }) X return Tuple { m: X * "E", n: X } sort by m
define "Query Sort By Expression": ({ 3, 1 }) X return Tuple { m: X * "E", n: X } sort by (m + 1) desc
define "Query Average": Avg(({ "W", "E" }) X return convert X to Decimal)
define "Aggregate": ({ 1, 2 }) X aggregate R starting 0: R + X + "W"
define "Aggregate Starting": ({ 1, 2 }) X aggregate R starting ("W"): R + X
define "Message": Message("W", true, 'code', 'Message', 'text')

// Combinations
define "Cast Choice Of List": cast "Choice Of List" as List<Integer>
define "Plain Choice Of List": if "E" = 5 then { 1, 2 } else 'none'
define "Cast Plain Choice Of List": cast "Plain Choice Of List" as List<Integer>
define "Cast Choice Of Tuple": (cast "Choice Of Tuple" as Tuple { a Integer, b String }).a
define "Cast Text As List": cast (if "E" = 6 then "Choice Of List" as Any else "E" as Any) as List<Integer>
define "Choice Of List Is List Of Any": "Choice Of List" is List<Any>
define "Choice Of List Is String": "Choice Of List" is String
define "Choice Of Tuples": if "E" = 5 then Tuple { a: "W" } else Tuple { b: 'x' }
define "Choice Of Tuples Element": "Choice Of Tuples".a
define "Null Choice As Integer": (if "E" = 6 then "Choice" else null) as Integer
define "List Of Any": List<Any>{ "W", 'x' }
define "If List": if "E" = 5 then { 1 } else { "W" }
define "If Tuple": if "E" = 5 then Tuple { a: 1 } else Tuple { a: "W" }
define "Coalesce Tuple": Coalesce(null as Tuple { a Integer }, Tuple { a: 1 }, Tuple { a: "W" })
define "Union Of Tuples": { Tuple { a: 1 } } union { Tuple { a: "W" } }
define "Tuple In List": Tuple { a: "E" } in { Tuple { a: 5 } }
define "Tuples Equivalent": Tuple { a: "E" } ~ Tuple { a: 5 }
define "List In List": { "E" } in { { 5 }, { 6 } }
define "Lists Of Lists Equal": { { "E" } } = { { 5 } }
define "Indexer Exact": { 1, 2, 3, 4, 5, 6 }["E"]
define "Quantity Value": (System.Quantity { value: "E", unit: 'mg' }).value
define "Quantity Value Wide": (System.Quantity { value: "W", unit: 'mg' }).value
define "Sort Wide": ({ 50, "W", 1 }) X sort desc
define "Without": ({ 5, 6 }) A without ({ "E" }) B such that A = B
define "Mode Of Tuples": Mode({ Tuple { a: "E" }, Tuple { a: 5 }, Tuple { a: 1 } })
define "Query Of Choices": (List<Choice<Integer, String>>{ "W", 'x' }) X return X is Integer
define "Implies": ("W" > 15) implies ("W" > 20)
define "To Concatenated Text": 'n = ' + ToString("E")
define "Between Wide": 20 between "W" and 50
define "Tuple Sum": Sum(({ Tuple { a: "W" }, Tuple { a: 1 } }) T return T.a)

// Functions
define function "Own Add"(a Integer, b Integer): a + b
define function "Overloaded"(a Integer): a * 2
define function "Overloaded"(a String): Length(a)
define function "Of Choice"(value Choice<Integer, String>): if value is Integer then (value as Integer) + 1 else 0
define function "Is Unknown"(value Integer, other Integer): value is null or other is null
define function "Of Tuple"(value Tuple { a Integer, b String }): value.a + Length(value.b)

define "Call Wide": "Own Add"(1, "W")
define "Call Plain": "Own Add"(1, 2)
define "Call Null": "Own Add"(null, "W")
define "Call Null Test": "Is Unknown"(null, "W")
define "Call Overload Wide": "Overloaded"("W")
define "Call Overload Text": "Overloaded"('abc')
define "Call Of Choice": "Of Choice"("Wide")
define "Call Of Choice Plain": "Of Choice"('x')
define "Call Of Tuple": "Of Tuple"({ a: "W", b: 'abc' })
define "Call Shared Definition": Shared."Shared Wide" + 1
define "Call Shared Wide": Shared."Add One"("W")
define "Call Shared Plain": Shared."Add One"(1)
define "Call Shared Boolean": Shared."Is Long"("W")
define "Call Shared List": Shared."First Of"("L")
define "Call Shared Tuple": Shared."Pair"("W").value
define "Call Shared Own": Shared."Own Wide"(2)

// Durations, differences and ages
define "Duration": days between @2014-01-15 and @2014-02-15
define "Duration In Range": "Duration" in Interval[10, 40]
define "Duration In Interval": Interval["Duration", 40]
define "Duration Of Dates": months between @2012-01-02 and @2012
define "Duration Of DateTimes": days between DateTime(2024, 1, 1) and DateTime(2024, 1, 10)
define "Duration Of Date And DateTime": days between @2024-01-01 and @2024-01-18T12:00:00.000
define "Duration Of Times": hours between @T06 and @T07:00:00
define "Duration In Weeks": weeks between @2014-01-15 and @2014-02
define "Difference Of Dates": difference in months between @2005 and @2006-07
define "Difference Of DateTimes": difference in hours between DateTime(2012, 3, 10) and @2012-03-11T02:30:00.000
define "Difference Of Times": difference in minutes between @T20 and @T23:25:15.555
define "Difference Exact": difference in days between @2024-01-01 and @2024-01-10
define "Seconds": seconds between @2012-03-10T22:05:09 and @2012-03-10T22:05:10.500
define "Milliseconds": milliseconds between @2012-03-10T22:05:09 and @2012-03-10T22:05:10.500
define "Duration Of Null": days between (null as Date) and @2024-01-10
define "Age At Of Dates": CalculateAgeInYearsAt(@2009, @2027-03-01)
define "Age At Of Dates Exact": CalculateAgeInYearsAt(@2009-03-01, @2027-03-01)
define "Age At On Birthday": CalculateAgeInYearsAt(@2009-03-01, @2027-03-01T00:00:00.000)
define "Age At On Birthday Is Adult": CalculateAgeInYearsAt(@2009-03-01, @2027-03-01T00:00:00.000) >= 18
define "Age At On Birthday Is Adult By Date": CalculateAgeInYearsAt(@2009-03-01, date from @2027-03-01T00:00:00.000) >= 18
define "Age At After Birthday": CalculateAgeInYearsAt(@2009-03-01, @2027-03-02T00:00:00.000)
define "Age Of Date": CalculateAgeInYears(@2009)
define "Age Of DateTime": CalculateAgeInMonths(@2027-02-01T00:00:00.000)
define "Age On Birthday": CalculateAgeInYears(ToDateTime(@2009-03-01))

define "Not Uncertain": 1 + 2

// Aggregates over values that are unknown because they were calculated from an uncertainty
define "Converted": ({ "W", "E" }) X return all convert X to Decimal
define "Converted Exact": ({ "E", 6 }) X return all convert X to Decimal
define "Avg Of Definition": Avg("Converted")
define "Avg Of Definition Exact": Avg("Converted Exact")
define "Avg Of Filtered": Avg(({ "W", "E" }) X where X > 3 return all convert X to Decimal)
define "Avg Of Division": Avg(({ "W", "E" }) X return all X / 2)
define "Avg Of Division Exact": Avg(({ "E", 7 }) X return all X / 2)
define "Avg Of Let": Avg(({ "W", "E" }) X let half: X / 2 return all half)
define "Avg Of Tuple Element": Avg((({ "W", "E" }) X return all { half: X / 2 }) T return all T.half)
define "Avg Of Two Sources": Avg(from ({ "W" }) X, ({ 1, 2 }) Y return all convert X to Decimal)
define function "Half"(value Integer): value / 2
define "Avg Of Function": Avg({ "Half"("W"), 1.0 })
define "Avg Of Function Exact": Avg({ "Half"("E"), 1.5 })
define "Sum Of Mixed": Sum({ "W", 2.5 })
define "Sum Of Mixed Exact": Sum({ "E", 2.5 })
define "Sum Of Modulo": Sum(({ "W", "E" }) X return all X mod 3)
define "Sum Of Quotient": Sum(({ "W", "E" }) X return all 100 div (X - 5 + 1))
define "Sum Of Undetermined": Sum({ Min({ "W", 20 }), 5 })
define "Max Of Converted": Max("Converted")
define "Median Of Mixed": Median({ "W", 2.5, 3.5 })
define "Count Of Converted": Count("Converted")
define "Count Of Converted Exact": Count("Converted Exact")
define "Count Of Null": Count((null as List<Integer>) X return all X / "W")
define "Exists Converted": exists "Converted"
define "Exists Converted Exact": exists "Converted Exact"
define "Mode Of Tuples Wide": Mode({ Tuple { a: "W" }, Tuple { a: 5 }, Tuple { a: 5 } })
define "Mode Of Lists": Mode({ { "W" }, { 5 }, { 5 } })
define "Mode Of Lists Exact": Mode({ { "E" }, { 5 }, { 1 } })
define "Mode Of Choices": Mode(({ "Wide", 'x', 'x' }) X return all X)
define "Mode Of Choices Exact": Mode(({ "Exact", 'x', 'x' }) X return all X)
define "Combine": Combine({ ToString("W"), 'x' })
define "Combine Exact": Combine({ ToString("E"), 'x' })

// A value that is null for a reason of its own is skipped
define "Avg Of Division With Null": Avg(({ "E", null, 7 }) X return all X / 2)
define "Avg Of If": Avg(({ "E", 7 }) X return all if X > 6 then "E" / 2 else null)
define "Max Of Last Of None": Max({ Last("Converted Exact" C where C > 100), 1.0 })
define "Max Of Last": Max({ Last("Converted"), 1.0 })
