/*
 * Copyright (c) 2027, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

namespace Hl7.Cql.Comparers;

/// <summary>
/// Gives a value a hash code that is cheaper to compute than the one of <see cref="ICqlComparer.GetHashCode(object)"/>
/// and tells fewer values apart.
/// </summary>
/// <remarks>
/// A value that has no quick hash code gets its full hash code instead. Two values that are equal have the same
/// quick hash code, or have none both. Two values for which this gives different hash codes are therefore not equal,
/// and only values for which it gives the same one need their full hash codes.
/// </remarks>
internal interface IQuickHashCodeProvider
{
    /// <summary>
    /// Gets the quick hash code of <paramref name="value"/>, or its full hash code when it has no quick one.
    /// </summary>
    /// <param name="value">The value to hash.</param>
    /// <param name="isFull"><see langword="true"/> when the result is the full hash code of the value.</param>
    int GetQuickHashCode(object value, out bool isFull);
}
