# 9. Nullological Operators Design Pattern

Parent document: [../copilot-instructions.md](../copilot-instructions.md)

## 9.0. Table of Contents

- [9. Nullological Operators Design Pattern](#9-nullological-operators-design-pattern)
- [9.0. Table of Contents](#90-table-of-contents)
- [9.1. Interface vs Implementation Return Types](#91-interface-vs-implementation-return-types)

## 9.1. Interface vs Implementation Return Types

9.1.1 **CRITICAL**: Nullological operators (IsNull, IsTrue, IsFalse) return `bool?` on the interface and on the implementation, even though the CQL specification guarantees they never return null

9.1.2 **Interface (`ICqlOperators`)**: ALWAYS declare return type as `bool?` (nullable)
9.1.2.1 Example: `bool? IsNull<T>(T value)`

9.1.2.2 Reason: Consistency with other CQL operators and proper binding logic

9.1.2.3 Ensures operator binding system works correctly across all operators

9.1.3 **Implementation (`CqlOperators`)**: also declares `bool?`, in `sdk/src/Hl7.Cql.Runtime/Operators/CqlOperators.NullologicalOperators.cs`
9.1.3.1 Example: `public bool? IsNull<T>(T value) => value is null;`

9.1.3.2 The bodies compare with `is null`, `== true` and `== false`, so the result is always `true` or `false`, as CQL specification §9.B requires

9.1.4 **Specification Reference**: CQL 1.5.3 §9.B (Nullological Operators)
9.1.4.1 `is null(argument Any) Boolean` - returns Boolean, not Boolean?

9.1.4.2 `is true(argument Boolean) Boolean` - returns Boolean, not Boolean?

9.1.4.3 `is false(argument Boolean) Boolean` - returns Boolean, not Boolean?

9.1.5 **DO NOT** change interface return types to `bool` even though spec says these never return null

9.1.6 **DO NOT** return null from the implementations
