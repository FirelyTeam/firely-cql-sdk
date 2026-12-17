/*
 * Copyright (c) 2025, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

namespace Hl7.Cql.CqlToElm
{
    internal record CoercionResult<T>(T Result, CoercionCost Cost)
    {
        public bool Success => Cost != CoercionCost.Incompatible;

        /// <summary>
        /// The rank of this conversion when overloads are compared: <see cref="Cost"/>, plus, for a promotion or
        /// demotion, the score of the conversion its element or point needs.
        /// </summary>
        /// <seealso cref="CoercionProvider.GetCoercionScore(Elm.TypeSpecifier, Elm.TypeSpecifier)"/>
        public int Score { get; init; } = (int)Cost;
    }
}
