library CollapseIntervalsOfAnyReferenceTest version '1.0.0'

define "UnknownInterval": collapse { Interval(null, null) }
define "UnknownIntervalPerDay": collapse { Interval(null, null) } per day
define "UnknownIntervalTwice": collapse { Interval(null, null), Interval(null, null) }
define "WholeDomainTwice": collapse { Interval[null, null], Interval[null, null] }
define "WholeDomainAndUnknownInterval": collapse { Interval(null, null), Interval[null, null] }
define "UnknownIntervalAndNull": collapse { Interval(null, null), null }
define "TypedNullList": collapse (null as List<Interval<Any>>)
