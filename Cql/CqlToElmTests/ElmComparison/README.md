# 1. ELM comparison

The translator census ([`TranslatorCensusTest`](../%28tests%29/TranslatorCensusTest.cs), described in [its README](../Input/Census/README.md)) compares the ELM the .NET translator emits with the reference ELM the Java translator produced for the same library. This folder holds the three steps of that comparison:

1. [`ElmNormalizer`](ElmNormalizer.cs) removes differences in spelling: in how ELM is written, never in what it means. Section [1.5.2. of the census README](../Input/Census/README.md#152-structural-comparison-with-the-reference-elm-a-gate-per-definition) lists its rules.
2. [`KnownDifferences`](KnownDifferences.cs) rewrites the known differences: shapes that differ, but mean the same. They are listed below.
3. [`ElmStructuralDiff`](ElmStructuralDiff.cs) compares what is left, per definition, and classifies every difference.

## 1.1. Known differences

A known difference is a pair of ELM shapes that mean the same, which the two translators do not always choose alike. Each is a rewrite from one shape into the other, applied to both sides before they are compared, so the two compare as equal whichever shape each translator chose. It names no library, statement or position, so it keeps working when the corpora change. It judges each node by what that node says about itself, so it can hide a real difference elsewhere that the node relies on: section [1.1.1.](#111-what-a-known-difference-cannot-see) lists what it cannot see. The census's ELM report gives how many nodes each known difference rewrote, per library and on each side, so that a reviewer can check it.

Every known difference has a unit test in [`KnownDifferencesTest`](../%28tests%29/KnownDifferencesTest.cs) that shows both shapes and why they mean the same, and the shapes it must leave alone. A difference that is not listed here is a real one: it keeps its statement out of the census's known-parity files until a translator change removes it.

| Known difference | Shapes | Why they mean the same | Tests in [`KnownDifferencesTest`](../%28tests%29/KnownDifferencesTest.cs) |
|---|---|---|---|
| [`WideningAs`](KnownDifferences.cs) | `As` of a value to a type it already has, to a choice type that includes its type, or to `System.Any`; and the value without the cast | The cast always succeeds and leaves the value as it is. A strict cast, and a cast to a narrower type, can fail, and are kept. The type of the value is its result type, or, for a cast written without one (as the reference translator writes the casts it inserts), the type that cast casts to. | `A_Cast_To_A_Wider_Choice_Is_The_Same_As_No_Cast`, `A_Cast_To_The_Same_Type_Is_The_Same_As_No_Cast`, `A_Cast_To_Any_Is_The_Same_As_No_Cast`, `A_Cast_That_Widens_Another_Cast_Without_A_Result_Type_Is_The_Same_As_That_Cast`, `A_Cast_That_Narrows_Another_Cast_Without_A_Result_Type_Is_Kept`, `A_Cast_Is_Applied_To_The_Reference_Side_Too`, `A_Cast_To_A_Narrower_Type_Is_Kept`, `A_Strict_Cast_Is_Kept` |

### 1.1.1. What a known difference cannot see

A rewrite looks at one node at a time, so two things stay out of its sight:

- **Which overload a call binds to, when the reference writes no signature.** The signature of a function call is compared where both sides write one, so a call that binds to another overload is a difference even when `WideningAs` has removed a cast from its argument; and a call without a signature where the reference writes one is a difference too. The reference writes no signature on the model conversions it inserts itself: where it writes none, a call to one of two overloads with the same number of operands and the same result type compares as equal to a call to the other. The census's signature check (see [its README](../Input/Census/README.md#151-independent-checkers-a-gate)) checks that every signature this translator does write names exactly one definition.
- **A result type on one side only.** `WideningAs` trusts each side's own result type for the value it casts, and the comparison does not compare a result type that only one side writes, which the reference often leaves out. A cast whose value is typed wrongly on this translator's side can therefore be removed without the type difference being seen.

## 1.2. Adding a known difference

A new known difference must:

- mean the same on both sides for every value, not only in the cases the corpora happen to contain;
- be applied to both sides, so that it does not depend on which translator chose which shape;
- come with a test showing both shapes, and a test of the closest shape that must not be rewritten;
- get a row in the table above.

A difference that a translator change can remove, because the .NET translator could just as well write the reference's shape, is a translator change, not a known difference.

## 1.3. Conversions

`ElmStructuralDiff` reports a conversion that only one side has, or two different conversions of the same operand, as one `ConversionPlacement`, and then compares what is converted. A conversion is one of the operators of the Type Operators section of the ELM schema ([`expression.xsd`](../../../Elm/Schema/expression.xsd)) that take one operand: `As`, `Convert`, the `To` operators (`ToDecimal`, `ToChars`, `ToList`, …), `CanConvert` and the `ConvertsTo` operators. `ElmStructuralDiffTest.The_Conversion_Nodes_Are_The_Unary_Type_Operators_Of_The_Schema` reads that section of the schema and fails when the list in `ElmStructuralDiff.ConversionNodes` differs from it.

The exceptions are deliberate, and documented next to the list:

- `Is` takes one operand but tests its type instead of converting it, so it is not a conversion.
- `ConvertQuantity` and `CanConvertQuantity` take a unit as a second operand, so they do not wrap a single expression.
- A call to a `FHIRHelpers` function whose name starts with `To`, such as `FHIRHelpers.ToConcept`, is a model conversion and counts as a conversion.
