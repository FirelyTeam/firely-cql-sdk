/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Hl7.Cql.Exceptions;

namespace Hl7.Cql.Operators.Errors;

/// <summary>
/// An <see cref="ICqlEvaluationError"/> reported by the CQL <c>Message</c> operator when its condition is true
/// and its severity is <c>Error</c>.
/// </summary>
/// <remarks>
/// Per the CQL specification (§9.B, Message), a message of severity <c>Error</c> "produces a run-time error and
/// return the message to the calling environment. This is the only severity that stops evaluation." It is thrown
/// as a <see cref="CqlException{TError}"/> of this type. On a context with
/// <see cref="Hl7.Cql.Runtime.CqlContext.RecordMessageErrors"/> set it is not thrown: the context records it, and
/// the calling environment reads it from <see cref="Hl7.Cql.Runtime.CqlContext.MessageErrors"/>.
/// </remarks>
public readonly record struct CqlMessageError : ICqlEvaluationError
{
    internal CqlMessageError(object? source, string? code, string? message)
    {
        Source = source;
        Code = code;
        Message = message;
    }

    /// <summary>The value of the <c>source</c> argument of the <c>Message</c> operator.</summary>
    public object? Source { get; }

    /// <summary>The value of the <c>code</c> argument of the <c>Message</c> operator.</summary>
    public string? Code { get; }

    /// <summary>The value of the <c>message</c> argument of the <c>Message</c> operator.</summary>
    public string? Message { get; }

    /// <inheritdoc/>
    public string GetMessage() =>
        (string.IsNullOrEmpty(Code), string.IsNullOrEmpty(Message)) switch
        {
            (true, true) => "A CQL Message of severity Error was reported without a code or a message.",
            (true, false) => Message!,
            (false, true) => Code!,
            (false, false) => $"{Code}: {Message}",
        };
}
