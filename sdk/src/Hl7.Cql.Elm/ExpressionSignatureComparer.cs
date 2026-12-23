/*
 * Copyright (c) 2024, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Hl7.Cql.Elm;

namespace Hl7.Cql.Compiler;

/// <summary>
/// Compares two ExpressionDefs by their signature. If they are Expressions, their names are compared, if they
/// are functions, their names and operand types are compared. Fluentness is not compared.
/// </summary>
internal class ExpressionSignatureComparer : IEqualityComparer<IDefinitionElement>
{
    public static ExpressionSignatureComparer Instance { get; } = new();

    public bool Equals(IDefinitionElement? x, IDefinitionElement? y)
    {
        if (x == null || y == null) return x == y;

        if (x.Name != y.Name)
            return false;

        // If we're dealing with pure expressiondefs, we're done.
        if (x is not IHasSignature && y is not IHasSignature)
            return true;

        if (x is not IHasSignature left || y is not IHasSignature right)
            return false;

        var leftSig = left.BuildSignatureFromOperands();
        var rightSig = right.BuildSignatureFromOperands();

        return leftSig.SequenceEqual(rightSig);
    }

    public int GetHashCode(IDefinitionElement obj) => HashCode.Combine(obj.Name);
}