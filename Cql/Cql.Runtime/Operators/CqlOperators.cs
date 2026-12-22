#pragma warning disable CS1591 // Missing XML comment for publicly visible type or member
/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Fhir.Metrics;
using Hl7.Cql.Abstractions;
using Hl7.Cql.Comparers;
using Hl7.Cql.Conversion;
using Hl7.Cql.Exceptions;
using Hl7.Cql.Iso8601;
using Hl7.Cql.Operators.Errors;
using Hl7.Cql.Primitives;
using Hl7.Cql.ValueSets;

namespace Hl7.Cql.Operators
{
    using TypeConverter = Conversion.TypeConverter;

    /// <summary>
    /// Implements <see cref="ICqlOperators"/>.
    /// </summary>
    internal partial class CqlOperators : ICqlOperators
    {
        /// <summary>
        /// Creates an instance.
        /// </summary>
        /// <param name="resolver">The type resolver to use.</param>
        /// <param name="converter">The type converter to use, or <see langword="null" />.  When <see langword="null" />, the result of <see cref="TypeConverter.Create"/> is used.</param>
        /// <param name="dataSource">The data source to use, or <see langword="null" />.  When <see langword="null" />, no data will be returned by any retrieve expression.</param>
        /// <param name="comparer">The comparer to use, or <see langword="null" />.  When <see langword="null" />, a new <see cref="CqlComparers"/> is used.</param>
        /// <param name="valueSets">The value set dictionary to use, or <see langword="null" />.  When <see langword="null" />, a new <see cref="HashValueSetDictionary"/> is used.</param>
        /// <param name="unitConverter">The unit converters to use, or <see langword="null" />.  When <see langword="null" />, a new <see cref="UnitConverter"/> is used.</param>
        /// <param name="now">The value upon which <see cref="ICqlOperators.Now"/> and <see cref="ICqlOperators.Today"/> are based, or <see langword="null" />.  When <see langword="null" />, the result of <see cref="DateTimeIso8601.UtcNow"/> is used.</param>
        /// <param name="enumComparer">The comparer to  use to compare enumerated values.</param>
        /// <param name="metricService">
        /// The <see cref="IMetricService"/> to use for UCUM unit conversions when <paramref name="comparer"/> or <paramref name="unitConverter"/> are not supplied,
        /// or <see langword="null"/> to use the default service.
        /// </param>
        /// <returns></returns>
        public static CqlOperators Create(
            TypeResolver resolver,
            TypeConverter? converter = null,
            IDataSource? dataSource = null,
            ICqlComparer? comparer = null,
            IValueSetDictionary? valueSets = null,
            IUnitConverter? unitConverter = null,
            DateTimeIso8601? now = null,
            ICqlComparer? enumComparer = null,
            IMetricService? metricService = null)
        {
            var operators = new CqlOperators(
                resolver,
                converter ?? TypeConverter.Create(),
                dataSource ?? new CompositeDataSource(),
                comparer ?? new CqlComparers(metricService),
                valueSets ?? new HashValueSetDictionary(),
                unitConverter ?? new UnitConverter(metricService),
                now ?? DateTimeIso8601.UtcNow,
                enumComparer ?? Comparers.EnumComparer.Default,
                metricService ?? Conversion.UcumConversionExtensions.Default);
            return operators;
        }

        private CqlOperators(
            TypeResolver typeResolver,
            TypeConverter typeConverter,
            IDataSource dataSource,
            ICqlComparer comparer,
            IValueSetDictionary valueSets,
            IUnitConverter unitConverter,
            DateTimeIso8601 now,
            ICqlComparer enumComparer,
            IMetricService metricService)
        {
            Comparer = comparer;
            ValueSets = valueSets;
            UnitConverter = unitConverter ?? throw new ArgumentNullException(nameof(unitConverter));
            EnumComparer = enumComparer;
            NowValue = new CqlDateTime(now);
            TypeResolver = typeResolver ?? throw new ArgumentNullException(nameof(typeResolver));
            TypeConverter = typeConverter ?? throw new ArgumentNullException(nameof(typeConverter));
            DataSource = dataSource;
            DataComparer = new ComparerBridge(this);
            EqualityComparer = new EqualityComparerBridge(this);
            MetricService = metricService;
        }

        /// <summary>
        /// Gets the implementation of <see cref="ICqlComparer{Object}"/> this execution uses.
        /// </summary>
        /// <remarks>
        /// This implementation must be able to compare many different types.  <see cref="CqlComparers"/> provides this functionality.
        /// </remarks>
        /// <seealso cref="CqlComparers"/>
        public ICqlComparer Comparer { get; set; }

        /// <summary>
        /// Gets the implementation of <see cref="IValueSetDictionary"/> to use.
        /// </summary>
        public IValueSetDictionary ValueSets { get; }
        public IUnitConverter UnitConverter { get; }
        private IMetricService MetricService { get; }

        public TypeResolver TypeResolver { get; }
        public TypeConverter TypeConverter { get; }

        /// <summary>
        /// Gets the implementation of <see cref="IDataSource"/> used to implement retrieve methods.
        /// </summary>
        public IDataSource DataSource { get; }
        public CqlDateTime NowValue { get; }

        private ComparerBridge DataComparer { get; }
        internal ICqlComparer EnumComparer { get; }

        /// <summary>
        /// Raised when the <see cref="ICqlOperators.Message{T}(T, string, string, string)"/> method is called in a CQL library.
        /// </summary>
        public event EventHandler<MessageEventArgs>? MessageReceived;

        public bool? EnumEqualsString(object? @enum, string? value) => EnumComparer.Equals(@enum!, value!, null);

        private const string ErrorSeverity = "Error";

        /// <summary>
        /// The largest number of errors <see cref="MessageErrors"/> keeps. Errors reported beyond it are dropped,
        /// so that a <c>Message</c> reached once per resource cannot keep an unbounded number of sources alive.
        /// </summary>
        internal const int MaxRecordedMessageErrors = 1000;

        private MessageErrorStore? _messageErrors;

        /// <summary>
        /// Whether a <c>Message</c> of severity <c>Error</c> is recorded in <see cref="MessageErrors"/> instead of
        /// being thrown.
        /// </summary>
        internal bool RecordMessageErrors { get; set; }

        /// <summary>
        /// Whether a <c>Message</c> of severity <c>Error</c> was reported through these operators.
        /// </summary>
        internal bool HasMessageErrors => Volatile.Read(ref _messageErrors) is { Errors.IsEmpty: false };

        /// <summary>
        /// The <c>Message</c> calls of severity <c>Error</c> reported through these operators, in the order they
        /// were reported, up to <see cref="MaxRecordedMessageErrors"/>. Each read takes a snapshot.
        /// </summary>
        internal IReadOnlyCollection<CqlMessageError> MessageErrors =>
            Volatile.Read(ref _messageErrors) is { } store ? store.Errors.ToArray() : [];

        /// <summary>
        /// Forgets the errors in <see cref="MessageErrors"/>.
        /// </summary>
        internal void ClearMessageErrors() => Volatile.Write(ref _messageErrors, null);

        /// <summary>
        /// Implements the CQL <c>Message</c> operator for a condition that is true: reports the message to
        /// <see cref="MessageReceived"/> and returns <paramref name="source"/>.
        /// </summary>
        /// <remarks>
        /// A message whose severity is <c>Error</c>, in any casing, stops the evaluation (spec §9.B, Message): once
        /// the listeners have been told, it is thrown as a <see cref="CqlException{TError}"/> of
        /// <see cref="CqlMessageError"/>. With <see cref="RecordMessageErrors"/> set it is recorded in
        /// <see cref="MessageErrors"/> instead, and the evaluation runs on.
        /// </remarks>
        /// <exception cref="CqlException{TError}">The severity is <c>Error</c> and
        /// <see cref="RecordMessageErrors"/> is not set.</exception>
        public T Message<T>(T source, string code, string severity, string message)
        {
            var isError = string.Equals(severity, ErrorSeverity, StringComparison.OrdinalIgnoreCase);
            // Read once, so that an error is either recorded or thrown even when the setting changes meanwhile.
            var record = isError && RecordMessageErrors;
            if (record)
                RecordMessageError(new CqlMessageError(source, code, message));

            var handler = MessageReceived;
            if (handler != null)
            {
                var args = new MessageEventArgs(source, code, message, severity);
                handler(this, args);
            }

            if (isError && !record)
                throw new CqlMessageError(source, code, message).ToException();

            return source;
        }

        private void RecordMessageError(CqlMessageError error)
        {
            var store = Volatile.Read(ref _messageErrors);
            if (store is null)
            {
                var created = new MessageErrorStore();
                store = Interlocked.CompareExchange(ref _messageErrors, created, null) ?? created;
            }
            store.Add(error);
        }

        /// <summary>
        /// The errors of one evaluation. It is published before its first error is added, so a reader checks
        /// <see cref="Errors"/> for content, not the store for presence.
        /// </summary>
        private sealed class MessageErrorStore
        {
            private int _reported;

            public ConcurrentQueue<CqlMessageError> Errors { get; } = new();

            public void Add(CqlMessageError error)
            {
                // The counter stops at the limit, so that it cannot overflow on a long evaluation.
                if (Volatile.Read(ref _reported) < MaxRecordedMessageErrors
                    && Interlocked.Increment(ref _reported) <= MaxRecordedMessageErrors)
                    Errors.Enqueue(error);
            }
        }

        public IEnumerable<R>? Select<T, R>(IEnumerable<T?>? source, Func<T?, R> select) =>
            source?.Select(select).ToList();

        public IEnumerable<TResult>? SelectMany<TSource, TResult>(IEnumerable<TSource>? source,
            Func<TSource, IEnumerable<TResult>> collectionSelector) =>
            source?.Where(t => t != null)
                .SelectMany(t => collectionSelector(t) ?? [])?
                .ToList();

        public IEnumerable<TResult>? SelectManyResults<TSource, TCollection, TResult>(IEnumerable<TSource>? source,
            Func<TSource, IEnumerable<TCollection>> collectionSelector,
            Func<TSource, TCollection, TResult> resultSelector) =>
            source == null ? null : source!.SelectMany(collectionSelector!, resultSelector!).ToList();


        public IEnumerable<T>? Where<T>(IEnumerable<T>? source, Func<T, bool?> lambda) =>
            source == null ? null : source.Where(x => lambda(x) ?? false).ToList();

        public TAccumulate? Aggregate<TSource, TAccumulate>(
            IEnumerable<TSource?>? source,
            Func<TAccumulate?, TSource?, TAccumulate?> lambda,
            TAccumulate? seed) =>
            source == null ? default : source.Aggregate(seed, lambda);

        public IValueSetFacade CreateValueSetFacade(CqlValueSet valueSet) => ValueSets.GetValueSet(valueSet);

        public object NotSupported() => throw new NotSupportedException();

        public T? Convert<T>(object? from) => TypeConverter.Convert<T>(from);

        public IEnumerable<T> Retrieve<T>(RetrieveParameters? parameters) where T : class =>
            DataSource.Retrieve<T>(parameters);
    }
}
#pragma warning restore CS1591 // Missing XML comment for publicly visible type or member