/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

namespace Hl7.Cql.Compiler
{
    /// <summary>
    /// Describes settings to control the behavior of <see cref="CodeBuilder"/>
    /// </summary>
    internal class CodeBuilderSettings
    {
        /// <summary>
        /// Allows a child scope to redefine an existing parent scope.  Default is <see langword="true" />
        /// </summary>
        /// <remarks>
        /// For example, consider this query:
        ///
        /// IinCC X
        ///    return
        ///    (
        ///        Tuple
        ///        {
        ///            sdate: start of X,
        ///            edate:
        ///            end of X,
        ///            ndate:
        ///            end of X + System.Quantity { value: DDiff, unit: 'day' }
        ///        }
        ///    ) X
        ///         return Tuple
        ///         {
        ///             CInterval: Interval[X.sdate, X.edate],
        ///             RInterval: Interval[X.sdate, X.ndate]
        ///         }
        ///
        /// Here, X is being used twice, because the source is a subquery.  X is used in the subquery and is also used
        /// in the main query.  ELM does not limit the scope of the first X to only the subquery as it probably should.
        /// </remarks>
        public bool AllowScopeRedefinition { get; init; } = true;

        /// <summary>
        /// When <see langword="true"/>, functions declared external will throw <see cref="NotImplementedException"/> at runtime
        /// if they are not found in customImplementations.  When <see langword="false"/>, an
        /// <see cref="InvalidOperationException"/> will be thrown during compilation if they are not found in customImplementations.
        /// The default value is <see langword="true"/>.
        /// </summary>
        public bool AllowUnresolvedExternals { get; init; } = true;

        /// <summary>
        /// When <see langword="true"/>, the compiler treats the result of a duration, difference or age calculation as a
        /// value that can be an uncertainty when it works out which values can hold one
        /// (<see cref="Uncertainty.UncertaintyAnalyzer"/>). The generated code does not depend on that.
        /// The default value is <see langword="false"/>.
        /// </summary>
        public bool UncertainIntegers { get; init; }

        public static readonly CodeBuilderSettings Default = new CodeBuilderSettings();
    }
}
