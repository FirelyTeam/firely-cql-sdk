/*
 * Copyright (c) 2025, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Hl7.Cql.Elm;

namespace Hl7.Cql.CqlToElm
{


    internal record SignatureMatchResult(IHasSignature Function,
        CoercionResult<Expression>[] Arguments,
        IDictionary<string, TypeSpecifier> GenericInferences, 
        SignatureMatchFlags Flags,
        Func<string?> Error)
    {
        /// <summary>
        /// The matches of the overloads that take an ambiguous call equally well; empty for any other match. Also empty where
        /// the call is ambiguous within one generic signature, whose parameters can be bound to several types equally well:
        /// no other overload ties then, and only <see cref="Error"/> lists the types.
        /// </summary>
        public IReadOnlyList<SignatureMatchResult> Tied { get; init; } = [];

        public CoercionCost MostExpensive => Arguments.Length == 0 ? CoercionCost.ExactMatch : Arguments.Max(op => op.Cost);
        public int TotalCost => Arguments.Sum(op => op.Score);
        public bool Compatible => Flags == SignatureMatchFlags.None && Arguments.All(op => op.Cost != CoercionCost.Incompatible);
        public bool HasTooFewArguments => Flags.HasFlag(SignatureMatchFlags.TooFewArguments);
        public bool HasTooManyArguments => Flags.HasFlag(SignatureMatchFlags.TooManyArguments);
        public bool IsAmbiguous => Flags.HasFlag(SignatureMatchFlags.Ambiguous);

        public override string ToString() =>
            $"{Function} [{(Compatible ? "OK" : "FAIL")}, {Enum.GetName(MostExpensive)}, total={TotalCost}]";
    }

    [Flags]
    internal enum SignatureMatchFlags
    {
        None = 0,
        TooFewArguments = 0x1,
        TooManyArguments = 0x2,
        Ambiguous = 0x4
    }
}
