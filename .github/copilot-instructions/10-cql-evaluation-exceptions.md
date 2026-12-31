# 10. CQL Evaluation Exceptions

Parent document: [../copilot-instructions.md](../copilot-instructions.md)

## 10.0. Table of Contents

- [10. CQL Evaluation Exceptions](#10-cql-evaluation-exceptions)
- [10.0. Table of Contents](#100-table-of-contents)
- [10.1. Rationale](#101-rationale)
- [10.2. Exception Hierarchy](#102-exception-hierarchy)
- [10.3. When to Use CqlException](#103-when-to-use-cqlexception)
- [10.4. Key Points](#104-key-points)

## 10.1. Rationale

10.1.1 **Why use `ICqlError` structs instead of plain .NET exceptions?**

The Firely CQL SDK uses a struct-based error pattern (`ICqlError` + `CqlException<TError>`) rather than conventional `new SomeException("message")` throws. This design was chosen for four reasons:

10.1.1.1 **Lazy message construction** — The human-readable message string is _not_ constructed at the throw site. It is constructed on demand inside `GetMessage()`, only when the exception message is actually read (e.g. when logging or displaying the error). This avoids unnecessary string allocations for errors that may be caught and handled without inspecting the message.

10.1.1.2 **Structured error metadata** — All the raw facts that caused the error (e.g. the unit and the CQL type it was applied to) are stored as typed properties on the struct, not embedded in an opaque string. Callers can inspect `((CqlException<CqlUnsupportedTemporalUnitError>)ex).Error.Unit` programmatically without parsing the message.

10.1.1.3 **Strongly-typed catch clauses** — Because each error kind is its own type parameter on `CqlException<TError>`, error handlers can catch `CqlException<CqlUcumYearArithmeticError>` specifically, making catch clauses self-documenting and avoiding substring matching on message text.

10.1.1.4 **Future internationalization** — Because `GetMessage()` is a method on the struct, it can be overridden or replaced with a locale-aware implementation in the future without changing throw sites. All the data needed to produce a translated message is already captured in the struct's properties. (Internationalization is not yet implemented.)

## 10.2. Exception Hierarchy

10.2.1 `Hl7.Cql.Abstractions` (assembly `HL7.Cql.Abstractions`) defines the exception types that carry an `ICqlError` payload:

- **`CqlException`** (`Hl7.Cql.Exceptions`) — public abstract base exception; message is derived from an `ICqlError` payload, which is not always an evaluation error
- **`CqlException<TError>`** (`Hl7.Cql.Exceptions`) — generic concrete exception wrapping a strongly-typed `ICqlError` struct payload

Only an evaluation error implements **`ICqlEvaluationError`** (`Hl7.Cql.Exceptions`), an `ICqlError`, so a host tells it from a failure inside the SDK with `catch (CqlException e) when (e.Error is ICqlEvaluationError)`. `CqlException.EvaluationFrames` names the CQL definitions that were being evaluated when it was thrown, innermost first, and `GetCqlEvaluationFrames()` reads the same from any other exception.

10.2.2 To define a new CQL evaluation error, create a `public readonly record struct` implementing `ICqlEvaluationError` (directly or through `ICqlArithmeticError`), declared without a positional parameter list.
  **IMPORTANT**: The struct must hold the **metadata** (raw facts like a unit name or value) as get-only properties, set by its constructor, NOT a pre-built message string. `GetMessage()` is responsible for constructing the human-readable message from that metadata:

```csharp
// ✅ CORRECT — struct holds metadata, GetMessage() constructs the message
// (CqlUnsupportedTemporalUnitError in sdk/src/HL7.Cql.Abstractions/Primitives/Errors/Errors.cs, abridged)
public readonly record struct CqlUnsupportedTemporalUnitError : ICqlArithmeticError
{
    internal CqlUnsupportedTemporalUnitError(string unit, string type)
    {
        Unit = unit;
        Type = type;
    }

    public string Unit { get; }
    public string Type { get; }

    public string GetMessage() =>
        $"The quantity unit '{Unit}' is not supported in {Type} arithmetic.";   // the real message also lists the units each type accepts
}

// ❌ WRONG — do NOT pass a pre-built message string
public readonly record struct CqlUnsupportedTemporalUnitError : ICqlArithmeticError
{
    internal CqlUnsupportedTemporalUnitError(string message) => Message = message;

    public string Message { get; }

    public string GetMessage() => Message;  // anti-pattern
}

// Throw it:
throw new CqlUnsupportedTemporalUnitError("h", "Date").ToException();
// Catch it:
catch (CqlException<CqlUnsupportedTemporalUnitError> e) { ... }
```

## 10.3. When to Use CqlException

10.3.1 **ALWAYS** create a specific `ICqlEvaluationError` struct and throw it as `CqlException<TError>` for any exception that should be raised during the evaluation of a CQL expression, instead of using general .NET exceptions like `InvalidOperationException` or `ArgumentException`.

10.3.2 Examples of when to use `CqlException<TError>`:

- Spec-mandated errors during date/time arithmetic (e.g. `CqlUcumYearArithmeticError`, `CqlUcumMonthArithmeticError`)
- Type mismatch errors at evaluation time
- Division by zero or other arithmetic failures
- Any error the CQL spec says "signals an error to the calling environment"

10.3.3 General .NET exceptions (`ArgumentException`, `InvalidOperationException`) are still appropriate for programming errors (e.g. invalid method arguments), as opposed to errors arising from evaluating CQL expressions at runtime.

## 10.4. Key Points

10.4.1 Exception infrastructure (`ICqlError`, `ICqlEvaluationError`, `ICqlArithmeticError`, `CqlException`, `CqlException<TError>`, `CqlErrorExtensions`, `CqlEvaluationFrame`) lives in `sdk/src/HL7.Cql.Abstractions/Exceptions/`, namespace `Hl7.Cql.Exceptions`.

10.4.2 Every public `ICqlError` value lives in an `Errors/` folder of the area that throws or returns it, with namespace `<namespace of that area>.Errors`, as `Hl7.Cql.Invocation/Toolkit/Errors/` does with `Hl7.Cql.Invocation.Toolkit.Errors`. An error the primitives throw goes in `HL7.Cql.Abstractions/Primitives/Errors/`, namespace `Hl7.Cql.Primitives.Errors`. This holds whether the error is thrown inside a `CqlException` or returned as a value. `Hl7.Cql.Exceptions` keeps only the exception machinery (10.4.1). Internal errors may stay in the namespace of the code that uses them.

10.4.3 A public error struct must also be registered in the `PublicAPI.Unshipped.txt` of its project.
