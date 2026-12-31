/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Hl7.Cql.Primitives;

namespace Hl7.Cql.Comparers;

partial class CqlComparers
{
    /// <summary>
    /// Guards every change of the comparer that is registered for a type of <see cref="DirectComparers"/>,
    /// so that <see cref="_directComparers"/> is always made from the registrations it follows.
    /// </summary>
    private readonly Lock _directComparersLock = new();

    private volatile DirectComparers _directComparers = DirectComparers.None;

    /// <summary>
    /// Whether two values of exactly <paramref name="type"/> are compared by a direct call to the comparer
    /// that is registered for that type.
    /// </summary>
    internal bool ComparesDirectly(Type type) =>
        _directComparers.Handles(type);

    /// <summary>
    /// Registers <paramref name="comparer"/> as the comparer for <paramref name="type"/>, in place of the
    /// comparer that is registered for it.
    /// </summary>
    private void SetComparer(Type type, ICqlComparer comparer)
    {
        if (!DirectComparers.IsCandidate(type))
        {
            Comparers.AddOrUpdate(type, comparer, (_, _) => comparer);
            return;
        }

        lock (_directComparersLock)
        {
            Comparers.AddOrUpdate(type, comparer, (_, _) => comparer);
            _directComparers = DirectComparers.From(Comparers);
        }
    }

    /// <summary>
    /// Compares two values with the comparer of <see cref="DirectComparers"/> for their type, or an uncertainty with an
    /// Integer. The latter are of different types, so values of the same type never pay for that test.
    /// </summary>
    /// <returns>
    /// <see langword="true"/> when <paramref name="order"/> is the comparison of <paramref name="x"/> with
    /// <paramref name="y"/>; <see langword="false"/> when the values have to be compared with the comparer
    /// that <see cref="SelectComparer"/> finds.
    /// </returns>
    private bool TryCompareDirectly(object x, object y, string? precision, out int? order)
    {
        var type = x.GetType();
        if (type == y.GetType())
        {
            var direct = _directComparers;
            if (type == typeof(CqlDate) && direct.Date is { } dateComparer)
            {
                order = dateComparer.Compare((CqlDate)x, (CqlDate)y, precision);
                return true;
            }
            if (type == typeof(string) && direct.String is { } stringComparer)
            {
                order = stringComparer.Compare((string)x, (string)y, precision);
                return true;
            }
            if (type == typeof(CqlDateTime) && direct.DateTime is { } dateTimeComparer)
            {
                order = dateTimeComparer.Compare((CqlDateTime)x, (CqlDateTime)y, precision);
                return true;
            }
            if (type == typeof(CqlCode) && direct.Code is { } codeComparer)
            {
                order = codeComparer.Compare((CqlCode)x, (CqlCode)y, precision);
                return true;
            }
            if (type == typeof(int) && direct.Int is { } intComparer)
            {
                order = intComparer.Compare((int)x, (int)y, precision);
                return true;
            }
        }
        else if (UncertainComparison.AreUncertaintyAndPoint(x, y, out var left, out var right)
            && _directComparers.Int is { } pointComparer)
        {
            order = left.IsCertain && right.IsCertain
                ? pointComparer.Compare(left.Low, right.Low, precision)
                : UncertainComparison.Compare(left, right);
            return true;
        }

        order = null;
        return false;
    }

    /// <summary>
    /// Tests two values for equivalence with the comparer of <see cref="DirectComparers"/> for their type.
    /// </summary>
    /// <returns>
    /// <see langword="true"/> when <paramref name="equivalent"/> is the equivalence of <paramref name="x"/>
    /// and <paramref name="y"/>; <see langword="false"/> when the values have to be tested with the comparer
    /// that <see cref="SelectComparer"/> finds.
    /// </returns>
    private bool TryEquivalentDirectly(object x, object y, string? precision, out bool equivalent)
    {
        var type = x.GetType();
        if (type == y.GetType())
        {
            var direct = _directComparers;
            if (type == typeof(CqlCode) && direct.Code is { } codeComparer)
            {
                equivalent = codeComparer.Equivalent((CqlCode)x, (CqlCode)y, precision);
                return true;
            }
            if (type == typeof(string) && direct.String is { } stringComparer)
            {
                equivalent = stringComparer.Equivalent((string)x, (string)y, precision);
                return true;
            }
            if (type == typeof(CqlDate) && direct.Date is { } dateComparer)
            {
                equivalent = dateComparer.Equivalent((CqlDate)x, (CqlDate)y, precision);
                return true;
            }
            if (type == typeof(CqlDateTime) && direct.DateTime is { } dateTimeComparer)
            {
                equivalent = dateTimeComparer.Equivalent((CqlDateTime)x, (CqlDateTime)y, precision);
                return true;
            }
            if (type == typeof(int) && direct.Int is { } intComparer)
            {
                equivalent = intComparer.Equivalent((int)x, (int)y, precision);
                return true;
            }
        }

        equivalent = false;
        return false;
    }

    /// <summary>
    /// The comparers registered for <see cref="int"/>, <see cref="string"/>, <see cref="CqlDate"/>,
    /// <see cref="CqlDateTime"/> and <see cref="CqlCode"/>, each under its own type.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A property holds the comparer that is registered for its type only when that comparer is an instance
    /// of exactly one of the classes named in <see cref="From"/>. For any other registered comparer the
    /// property is <see langword="null"/>, and <see cref="SelectComparer"/> finds the comparer.
    /// </para>
    /// <para>
    /// For two values of exactly the type of a property, <see cref="CqlComparer{T}.Compare"/> and
    /// <see cref="CqlComparer{T}.Equivalent"/> of that comparer are the calls that
    /// <see cref="ICqlComparer.Compare"/> and <see cref="IEquivalenceComparer.Equivalent"/> of the same
    /// comparer make. A class may be added to <see cref="From"/> only when that holds for it: it derives
    /// from <see cref="CqlComparer{T}"/>, it leaves <see cref="CqlComparer{T}.CanCompare"/> as it is, and
    /// it does not implement <see cref="ICqlComparer"/> again.
    /// </para>
    /// <para>
    /// An instance is immutable.
    /// </para>
    /// </remarks>
    private sealed class DirectComparers
    {
        public static DirectComparers None { get; } = new(null, null, null, null, null);

        private DirectComparers(
            CqlComparer<int>? @int,
            CqlComparer<string>? @string,
            CqlComparer<CqlDate>? date,
            CqlComparer<CqlDateTime>? dateTime,
            CqlComparer<CqlCode>? code)
        {
            Int = @int;
            String = @string;
            Date = date;
            DateTime = dateTime;
            Code = code;
        }

        public CqlComparer<int>? Int { get; }
        public CqlComparer<string>? String { get; }
        public CqlComparer<CqlDate>? Date { get; }
        public CqlComparer<CqlDateTime>? DateTime { get; }
        public CqlComparer<CqlCode>? Code { get; }

        /// <summary>
        /// Whether <paramref name="type"/> is a type that an instance can hold a comparer for.
        /// </summary>
        public static bool IsCandidate(Type type) =>
            type == typeof(int)
            || type == typeof(string)
            || type == typeof(CqlDate)
            || type == typeof(CqlDateTime)
            || type == typeof(CqlCode);

        /// <summary>
        /// Whether this instance holds a comparer for <paramref name="type"/>.
        /// </summary>
        public bool Handles(Type type) =>
            (type == typeof(int) && Int is not null)
            || (type == typeof(string) && String is not null)
            || (type == typeof(CqlDate) && Date is not null)
            || (type == typeof(CqlDateTime) && DateTime is not null)
            || (type == typeof(CqlCode) && Code is not null);

        /// <summary>
        /// Creates an instance from the comparers that are registered in <paramref name="comparers"/>.
        /// </summary>
        public static DirectComparers From(ConcurrentDictionary<Type, ICqlComparer> comparers)
        {
            return new(
                registered<int>(typeof(DefaultCqlComparer<int>)),
                registered<string>(typeof(StringCqlComparer)),
                registered<CqlDate>(typeof(InterfaceCqlComparer<CqlDate>)),
                registered<CqlDateTime>(typeof(InterfaceCqlComparer<CqlDateTime>)),
                registered<CqlCode>(typeof(CqlCodeCqlComparer), typeof(CqlCodeCqlEquivalentComparer)));

            CqlComparer<T>? registered<T>(params ReadOnlySpan<Type> comparerTypes) =>
                comparers.TryGetValue(typeof(T), out var comparer) && comparerTypes.Contains(comparer.GetType())
                    ? (CqlComparer<T>)comparer
                    : null;
        }
    }
}
