library ListTypeTestsReferenceTest version '1.0.0'

define "ListOfChoiceIsListOfInteger": List<Choice<Integer, String>>{ 1, 2 } is List<Integer>
define "ListOfChoiceIsListOfString": List<Choice<Integer, String>>{ 1, 2 } is List<String>
define "MixedListIsListOfInteger": List<Choice<Integer, String>>{ 1, 'a' } is List<Integer>
define "ListWithNullIsListOfInteger": { 1, null } is List<Integer>
define "ListWithNullIsListOfString": { 1, null } is List<String>
define "EmptyListIsListOfAny": List<Integer>{} is List<Any>
define "EmptyListIsListOfInteger": List<Integer>{} is List<Integer>
define "ListOfNullIsListOfAny": { null } is List<Any>
define "ListOfNullIsListOfInteger": { null } is List<Integer>
define "ListOfAnyIsListOfInteger": List<Any>{ 1, 2 } is List<Integer>
define "AsListWithNull": { 1, null } as List<Integer>
define "AsEmptyList": {} as List<Integer>
define "CastAsEmptyList": cast {} as List<Integer>
define "AsListOfNull": { null } as List<Integer>
define "AsListOfAny": List<Any>{ 1, 2 } as List<Integer>
define "AsMixedList": List<Any>{ 1, 'a' } as List<Integer>
define "CastMixedList": cast List<Any>{ 1, 'a' } as List<Integer>
