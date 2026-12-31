library UncertaintyShapesSharedTest version '1.0.0'

define "Shared Months": months between @2014-01-15 and @2014

define "Shared Plain": 5

define function "Add One"(value Integer): value + 1

define function "Is Long"(value Integer): value > 30

define function "Pair"(value Integer): { value: value, plain: 1 }

define function "First Of"(items List<Integer>): First(items)

define function "Own Months"(start Date): months between start and @2014

define function "Text Length"(value String): Length(value)
