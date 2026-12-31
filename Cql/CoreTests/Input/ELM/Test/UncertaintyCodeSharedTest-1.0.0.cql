library UncertaintyCodeSharedTest version '1.0.0'

define "Wide": if 1 = 1 then days between DateTime(2014, 1, 15) and DateTime(2014, 2) else 'none'

define "Shared Wide": "Wide" as Integer

define function "Add One"(value Integer): value + 1

define function "Is Long"(value Integer): value > 30

define function "First Of"(items List<Integer>): First(items)

define function "Pair"(value Integer): { value: value, plain: 1 }

define function "Own Wide"(factor Integer): factor * "Shared Wide"
