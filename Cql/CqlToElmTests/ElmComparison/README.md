# 1. ELM comparison

The translator census ([`TranslatorCensusTest`](../(tests)/TranslatorCensusTest.cs), described in [its README](../Input/Census/README.md)) compares the ELM the .NET translator emits with the reference ELM the Java translator produced for the same library. This folder holds the three steps of that comparison:

1. [`ElmNormalizer`](ElmNormalizer.cs) removes differences in spelling: in how ELM is written, never in what it means. Section [1.5.2. of the census README](../Input/Census/README.md#152-structural-comparison-with-the-reference-elm-a-gate-per-statement) lists its rules.
2. [`KnownDifferences`](KnownDifferences.cs) rewrites the known differences: shapes that differ, but mean the same. They are listed below.
3. [`ElmStructuralDiff`](ElmStructuralDiff.cs) compares what is left, per statement, and classifies every difference.

## 1.1. Known differences

A known difference is a pair of ELM shapes that mean the same, which the two translators do not always choose alike. Each is a rewrite from one shape into the other, applied to both sides before they are compared, so the two compare as equal whichever shape each translator chose. It names no library, statement or position, so it keeps working when the corpora change, and it cannot hide a real difference that happens to sit where a known one was.

Every known difference has a unit test in [`KnownDifferencesTest`](../(tests)/KnownDifferencesTest.cs) that shows both shapes and why they mean the same, and the shapes it must leave alone. A difference that is not listed here is a real one: it keeps its statement out of the census's known-parity files until a translator change removes it.

| Known difference | Shapes | Why they mean the same | Tests |
|---|---|---|---|
| `WideningAs` | `As` of a value to a type it already has, to a choice type that includes its type, or to `System.Any`; and the value without the cast | The cast always succeeds and leaves the value as it is. A strict cast, and a cast to a narrower type, can fail, and are kept. | `A_Cast_To_A_Wider_Choice_Is_The_Same_As_No_Cast`, `A_Cast_To_The_Same_Type_Is_The_Same_As_No_Cast`, `A_Cast_To_Any_Is_The_Same_As_No_Cast`, `A_Cast_To_A_Narrower_Type_Is_Kept`, `A_Strict_Cast_Is_Kept` |

## 1.2. Adding a known difference

A new known difference must:

- mean the same on both sides for every value, not only in the cases the corpora happen to contain;
- be applied to both sides, so that it does not depend on which translator chose which shape;
- come with a test showing both shapes, and a test of the closest shape that must not be rewritten;
- get a row in the table above.

A difference that a translator change can remove, because the .NET translator could just as well write the reference's shape, is a translator change, not a known difference.
