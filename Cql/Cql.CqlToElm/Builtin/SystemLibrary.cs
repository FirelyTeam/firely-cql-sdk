/*
 * Copyright (c) 2023, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Hl7.Cql.Elm;
using static Hl7.Cql.Elm.SystemTypes;

namespace Hl7.Cql.CqlToElm.Builtin
{
    /// <summary>
    /// A Library that represents all the functions defined in the CQL spec.
    /// </summary>
    internal class SystemLibrary : Library, ISymbolScope
    {
        public SystemLibrary()
        {
            identifier = new VersionedIdentifier() { id = SystemModelPrefix, version = SystemModelVersion };

            var fields = typeof(SystemLibrary)
                .GetFields(BindingFlags.Public | BindingFlags.Static)
                .Where(field => typeof(IDefinitionElement).IsAssignableFrom(field.FieldType))
                .Where(field => !field.IsDefined(typeof(OperatorOnlyAttribute), inherit: false));
            foreach (var field in fields)
            {
                var value = field.GetValue(null) as IDefinitionElement;
#if DEBUG
                if (value is null)
                    throw new InvalidOperationException();
#endif
                symbols.Add(value!.Name, value);
            }
        }
        private readonly Dictionary<string, IDefinitionElement> symbols = new();

        public string Name => "System";

        public void Dispose() { } // do nothing

        public bool TryAdd(IDefinitionElement symbol) => throw new NotSupportedException($"Symbols cannot be added to the System scope.");

        public bool TryResolveSymbol(string identifier, [NotNullWhen(true)] out IDefinitionElement? symbol) =>
            symbols.TryGetValue(identifier, out symbol);

        /// <summary>
        /// The functions of this name that this library defines.
        /// </summary>
        public bool TryResolveSystemFunction(string identifier, [NotNullWhen(true)] out IFunctionElement? symbol)
        {
            if (symbols.TryGetValue(identifier, out var local) && local is IFunctionElement function)
            {
                symbol = function;
                return true;
            }
            symbol = null;
            return false;
        }

        public ISymbolScope EnterScope(string name) => throw new NotSupportedException($"You cannot enter a scope from the System scope.");

        public IEnumerator<IDefinitionElement> GetEnumerator() => symbols.Values.GetEnumerator();
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

        public IEnumerable<ReferencedLibrary> ReferencedLibraries => Enumerable.Empty<ReferencedLibrary>();

        /// <summary>
        /// The FHIRPath functions that the spec's FHIRPath translation appendix maps onto CQL, by the names they are
        /// invoked with in method syntax, as <c>X.first()</c>, and <c>descendents</c>, the spelling of <c>descendants</c>
        /// in the ELM schema, which is accepted as well (see <see cref="Descendants"/>).
        /// </summary>
        public static readonly IReadOnlySet<string> FhirPathMethodNames = new HashSet<string>(StringComparer.Ordinal)
        {
            "aggregate", "abs", "all", "allFalse", "allTrue", "anyFalse", "anyTrue", "as", "ceiling", "children", "combine",
            "conformsTo", "contains", "convertsToBoolean", "convertsToDate", "convertsToDateTime", "convertsToDecimal",
            "convertsToInteger", "convertsToQuantity", "convertsToTime", "count", "descendants", "descendents", "distinct", "empty",
            "endsWith", "exclude", "exists", "exp", "first", "floor", "hasValue", "iif", "indexOf", "intersect", "is",
            "isDistinct", "last", "lastIndexOf", "length", "ln", "log", "lower", "matches", "memberOf", "ofType", "not",
            "now", "power", "repeat", "replace", "replaceMatches", "round", "select", "single", "skip", "sqrt", "startsWith",
            "subsetOf", "substring", "subsumes", "subsumedBy", "supersetOf", "tail", "take", "timeOfDay", "toBoolean",
            "toChars", "toDate", "toDateTime", "today", "toDecimal", "toInteger", "toQuantity", "toString", "toTime", "trace",
            "truncate", "union", "upper", "where",
        };

        /// <summary>
        /// The System operator a FHIRPath method translates to, for the methods this translator implements:
        /// <c>X.union(Y)</c>, <c>X.intersect(Y)</c> and <c>X.exclude(Y)</c>, which the spec defines as <c>X union Y</c>,
        /// <c>X intersect Y</c> and <c>X except Y</c>; null for any other name. The method <c>descendants</c> is not one of
        /// them: it is the fluent function <see cref="Descendants"/>.
        /// </summary>
        public static OverloadedFunctionDef? FhirPathMethod(string name) => name switch
        {
            "union" => Union,
            "intersect" => Intersect,
            "exclude" => Except,
            _ => null,
        };

        /// <summary>
        /// The System function a FHIRPath method is a call to, for the methods the spec's FHIRPath translation appendix
        /// defines as the function of the same name with the target as its first argument, as <c>X.toString()</c> is
        /// <c>ToString(X)</c> and <c>X.round(Y)</c> is <c>Round(X, Y)</c>; null for any other name.
        /// </summary>
        public static string? FhirPathMethodFunction(string name) => name switch
        {
            "abs" => "Abs",
            "allTrue" => "AllTrue",
            "anyTrue" => "AnyTrue",
            "ceiling" => "Ceiling",
            "convertsToBoolean" => "ConvertsToBoolean",
            "convertsToDate" => "ConvertsToDate",
            "convertsToDateTime" => "ConvertsToDateTime",
            "convertsToDecimal" => "ConvertsToDecimal",
            "convertsToInteger" => "ConvertsToInteger",
            "convertsToQuantity" => "ConvertsToQuantity",
            "convertsToTime" => "ConvertsToTime",
            "count" => "Count",
            "endsWith" => "EndsWith",
            "exp" => "Exp",
            "first" => "First",
            "floor" => "Floor",
            "last" => "Last",
            "length" => "Length",
            "ln" => "Ln",
            "log" => "Log",
            "lower" => "Lower",
            "matches" => "Matches",
            "power" => "Power",
            "replaceMatches" => "ReplaceMatches",
            "round" => "Round",
            "startsWith" => "StartsWith",
            "substring" => "Substring",
            "subsumes" => "Subsumes",
            "subsumedBy" => "SubsumedBy",
            "toBoolean" => "ToBoolean",
            "toChars" => "ToChars",
            "toDate" => "ToDate",
            "toDateTime" => "ToDateTime",
            "toDecimal" => "ToDecimal",
            "toInteger" => "ToInteger",
            "toQuantity" => "ToQuantity",
            "toString" => "ToString",
            "toTime" => "ToTime",
            "truncate" => "Truncate",
            "upper" => "Upper",
            _ => null,
        };

        private static SystemFunction<T> nullary<T>(TypeSpecifier result, string? name = null) where T : Expression =>
            new(EmptyOperands, result, name ?? typeof(T).Name);
        private static SystemFunction<T> unary<T>(TypeSpecifier argument, TypeSpecifier result, string? name = null,
            Func<InvocationBuilder, Expression[], Expression>? invoker = null) where T : Expression =>
            new(new[] { argument }, result, name ?? typeof(T).Name, invoker: invoker);
        // ConvertsToX(argument Any) Boolean, tested on the System value of an argument of a model type.
        private static SystemFunction<T> convertsTo<T>() where T : Expression
        {
            var function = unary<T>(AnyType, BooleanType);
            return function.InvokeWith((builder, args) => Invokers.ConvertsTo(function, builder, args));
        }
        private static SystemFunction<T> unaryWithPrecision<T>(TypeSpecifier argument, TypeSpecifier result, string? name = null) where T : Expression =>
            new(new[] { argument, StringType }, result, name ?? typeof(T).Name, 1);
        private static SystemFunction<T> binary<T>(TypeSpecifier first, TypeSpecifier second, TypeSpecifier result, string? name = null) where T : Expression =>
            new(new[] { first, second }, result, name ?? typeof(T).Name);
        private static SystemFunction<T> binaryWithPrecision<T>(TypeSpecifier first, TypeSpecifier second, TypeSpecifier result, string? name = null) where T : Expression =>
            new(new[] { first, second, StringType, }, result, name ?? typeof(T).Name, 2);
        private static SystemFunction<T> nary<T>(TypeSpecifier[] operands, int requiredParameterCount, TypeSpecifier result, string? name = null) where T : Expression =>
            new(operands, result, name ?? typeof(T).Name, requiredParameterCount);
        private static SystemFunction<T> nary<T>(TypeSpecifier operandType, int operandCount, int requiredParameterCount, TypeSpecifier result) where T : Expression =>
            new(Enumerable.Range(0, operandCount).Select(i => operandType).ToArray(), result, typeof(T).Name, requiredParameterCount);
        private static SystemFunction<T> aggregate<T>(TypeSpecifier source, TypeSpecifier result) where T : AggregateExpression =>
            new(new[] { source.ToListType() }, result, typeof(T).Name);

        public static readonly TypeSpecifier[] EmptyOperands = System.Array.Empty<TypeSpecifier>();

        private static readonly ParameterTypeSpecifier T = new ParameterTypeSpecifier { parameterName = nameof(T) };

        // Note: generic T does not match List<T> or Interval<T>.
        // For functions that could take a T, a List<T>, or an Interval<T> and need to know what T is (e.g., because the function returns the same type as a parameter),
        // you need to create an OverloadedFunctionDef that accepts all 3 variants.
        // If you don't need T for anything other than parameter matching, you can use Any, which should match Lists and Intervals.
        // Alphabetized
        public static OverloadedFunctionDef Abs = unary<Abs>(T, T).For(T, NumericTypes);
        public static OverloadedFunctionDef Add = binary<Add>(T, T, T).For(T, new[] { IntegerType, LongType, DecimalType, QuantityType })
            .Combine(binary<Add>(T, QuantityType, T).For(T, DateType, DateTimeType, TimeType))
            .Combine(binary<Concatenate>(StringType, StringType, StringType, "Add"));

        public static SystemFunction<Elm.CalculateAge> AgeInYears = nullary<Elm.CalculateAge>(IntegerType, "AgeInYears")
            .InvokeWithPatientBirthDate(Invokers.AgeInYears);
        public static SystemFunction<Elm.CalculateAge> AgeInMonths = nullary<Elm.CalculateAge>(IntegerType, "AgeInMonths")
            .InvokeWithPatientBirthDate(Invokers.AgeInMonths);
        public static SystemFunction<Elm.CalculateAge> AgeInWeeks = nullary<Elm.CalculateAge>(IntegerType, "AgeInWeeks")
            .InvokeWithPatientBirthDate(Invokers.AgeInWeeks);
        public static SystemFunction<Elm.CalculateAge> AgeInDays = nullary<Elm.CalculateAge>(IntegerType, "AgeInDays")
            .InvokeWithPatientBirthDate(Invokers.AgeInDays);
        public static SystemFunction<Elm.CalculateAge> AgeInHours = nullary<Elm.CalculateAge>(IntegerType, "AgeInHours")
            .InvokeWithPatientBirthDate(Invokers.AgeInHours);
        public static SystemFunction<Elm.CalculateAge> AgeInMinutes = nullary<Elm.CalculateAge>(IntegerType, "AgeInMinutes")
            .InvokeWithPatientBirthDate(Invokers.AgeInMinutes);
        public static SystemFunction<Elm.CalculateAge> AgeInSeconds = nullary<Elm.CalculateAge>(IntegerType, "AgeInSeconds")
            .InvokeWithPatientBirthDate(Invokers.AgeInSeconds);

        public static OverloadedFunctionDef AgeInYearsAt = unary<Elm.CalculateAgeAt>(T, IntegerType, "AgeInYearsAt")
            .InvokeWithPatientBirthDate(Invokers.AgeInYearsAt)
            .For(T, DateType, DateTimeType);
        public static OverloadedFunctionDef AgeInMonthsAt = unary<Elm.CalculateAgeAt>(T, IntegerType, "AgeInMonthsAt")
            .InvokeWithPatientBirthDate(Invokers.AgeInMonthsAt)
            .For(T, DateType, DateTimeType);
        public static OverloadedFunctionDef AgeInWeeksAt = unary<Elm.CalculateAgeAt>(T, IntegerType, "AgeInWeeksAt")
            .InvokeWithPatientBirthDate(Invokers.AgeInWeeksAt)
            .For(T, DateType, DateTimeType);
        public static OverloadedFunctionDef AgeInDaysAt = unary<Elm.CalculateAgeAt>(T, IntegerType, "AgeInDaysAt")
            .InvokeWithPatientBirthDate(Invokers.AgeInDaysAt)
            .For(T, DateType, DateTimeType);
        public static SystemFunction<Elm.CalculateAgeAt> AgeInHoursAt = unary<Elm.CalculateAgeAt>(DateTimeType, IntegerType, "AgeInHoursAt")
            .InvokeWithPatientBirthDate(Invokers.AgeInHoursAt);
        public static SystemFunction<Elm.CalculateAgeAt> AgeInMinutesAt = unary<Elm.CalculateAgeAt>(DateTimeType, IntegerType, "AgeInMinutesAt")
            .InvokeWithPatientBirthDate(Invokers.AgeInMinutesAt);
        public static SystemFunction<Elm.CalculateAgeAt> AgeInSecondsAt = unary<Elm.CalculateAgeAt>(DateTimeType, IntegerType, "AgeInSecondsAt")
            .InvokeWithPatientBirthDate(Invokers.AgeInSecondsAt);


        public static SystemFunction<AllTrue> AllTrue = aggregate<AllTrue>(BooleanType, BooleanType);
        public static SystemFunction<And> And = binary<And>(BooleanType, BooleanType, BooleanType);
        public static SystemFunction<AnyTrue> AnyTrue = aggregate<AnyTrue>(BooleanType, BooleanType);
        public static OverloadedFunctionDef AnyInValueSet = binary<AnyInValueSet>(T, ValueSetType, BooleanType).For(T, StringType.ToListType(), CodeType.ToListType(), ConceptType.ToListType());
        public static OverloadedFunctionDef Avg = aggregate<Avg>(T, T).For(T, DecimalType, QuantityType);
        [OperatorOnly]
        public static OverloadedFunctionDef Between = nary<Between>(new[] { T, T, T }, 3, BooleanType).For(T, OrderedTypes.ToArray());

        public static OverloadedFunctionDef CalculateAgeInYears = unary<Elm.CalculateAge>(T, IntegerType, "CalculateAgeInYears").For(T, DateType, DateTimeType);
        public static OverloadedFunctionDef CalculateAgeInMonths = unary<Elm.CalculateAge>(T, IntegerType, "CalculateAgeInMonths").For(T, DateType, DateTimeType);
        public static OverloadedFunctionDef CalculateAgeInWeeks = unary<Elm.CalculateAge>(T, IntegerType, "CalculateAgeInWeeks").For(T, DateType, DateTimeType);
        public static OverloadedFunctionDef CalculateAgeInDays = unary<Elm.CalculateAge>(T, IntegerType, "CalculateAgeInDays").For(T, DateType, DateTimeType);
        // The DateTime overloads of CalculateAgeInWeeks and CalculateAgeInDays on their own, for AgeInWeeks() and AgeInDays().
        // They are internal so that the constructor does not add them to the library's symbols next to the overloads above.
        internal static readonly SystemFunction<Elm.CalculateAge> CalculateAgeInWeeksOfDateTime = unary<Elm.CalculateAge>(DateTimeType, IntegerType, "CalculateAgeInWeeks");
        internal static readonly SystemFunction<Elm.CalculateAge> CalculateAgeInDaysOfDateTime = unary<Elm.CalculateAge>(DateTimeType, IntegerType, "CalculateAgeInDays");
        public static SystemFunction<Elm.CalculateAge> CalculateAgeInHours = unary<Elm.CalculateAge>(DateTimeType, IntegerType, "CalculateAgeInHours");
        public static SystemFunction<Elm.CalculateAge> CalculateAgeInMinutes = unary<Elm.CalculateAge>(DateTimeType, IntegerType, "CalculateAgeInMinutes");
        public static SystemFunction<Elm.CalculateAge> CalculateAgeInSeconds = unary<Elm.CalculateAge>(DateTimeType, IntegerType, "CalculateAgeInSeconds");

        public static OverloadedFunctionDef CalculateAgeInYearsAt = binary<CalculateAgeAt>(T, T, IntegerType, "CalculateAgeInYearsAt").For(T, DateType, DateTimeType);
        public static OverloadedFunctionDef CalculateAgeInMonthsAt = binary<CalculateAgeAt>(T, T, IntegerType, "CalculateAgeInMonthsAt").For(T, DateType, DateTimeType);
        public static OverloadedFunctionDef CalculateAgeInWeeksAt = binary<CalculateAgeAt>(T, T, IntegerType, "CalculateAgeInWeeksAt").For(T, DateType, DateTimeType);
        public static OverloadedFunctionDef CalculateAgeInDaysAt = binary<CalculateAgeAt>(T, T, IntegerType, "CalculateAgeInDaysAt").For(T, DateType, DateTimeType);
        public static SystemFunction<CalculateAgeAt> CalculateAgeInHoursAt = binary<CalculateAgeAt>(DateTimeType, DateTimeType, IntegerType, "CalculateAgeInHoursAt");
        public static SystemFunction<CalculateAgeAt> CalculateAgeInMinutesAt = binary<CalculateAgeAt>(DateTimeType, DateTimeType, IntegerType, "CalculateAgeInMinutesAt");
        public static SystemFunction<CalculateAgeAt> CalculateAgeInSecondsAt = binary<CalculateAgeAt>(DateTimeType, DateTimeType, IntegerType, "CalculateAgeInSecondsAt");

        public static SystemFunction<CanConvertQuantity> CanConvertQuantity = binary<CanConvertQuantity>(QuantityType, StringType, BooleanType);
        public static SystemFunction<Ceiling> Ceiling = unary<Ceiling>(DecimalType, IntegerType);
        public static OverloadedFunctionDef Coalesce = nary<Coalesce>(new[] { T, T, T, T, T }, 2, T).WithListAndIntervalVariants(T).Combine(unary<Coalesce>(T.ToListType(), T));
        public static OverloadedFunctionDef Collapse = unary<Collapse>(T.ToIntervalType().ToListType(), T.ToIntervalType().ToListType())
                .For(T, IntegerType, LongType, DecimalType, QuantityType, DateType, DateTimeType, TimeType)
                .Combine(binary<Collapse>(T.ToIntervalType().ToListType(), QuantityType, T.ToIntervalType().ToListType())
                    .For(T, IntegerType, LongType, DecimalType, QuantityType, DateType, DateTimeType, TimeType));
        public static SystemFunction<Combine> Combine = nary<Combine>(new TypeSpecifier[] { StringType.ToListType(), StringType }, 1, StringType);
        public static SystemFunction<Concatenate> Concatenate = binary<Concatenate>(StringType, StringType, StringType);
        public static OverloadedFunctionDef Contains = OverloadedFunctionDef.Create(binary<Contains>(T.ToListType(), T, BooleanType), binaryWithPrecision<Contains>(T.ToIntervalType(), T, BooleanType));
        public static SystemFunction<ConvertQuantity> ConvertQuantity = binary<ConvertQuantity>(QuantityType, StringType, QuantityType);
        public static SystemFunction<ConvertsToBoolean> ConvertsToBoolean = convertsTo<ConvertsToBoolean>();
        public static SystemFunction<ConvertsToDate> ConvertsToDate = convertsTo<ConvertsToDate>();
        public static SystemFunction<ConvertsToDateTime> ConvertsToDateTime = convertsTo<ConvertsToDateTime>();
        public static SystemFunction<ConvertsToDecimal> ConvertsToDecimal = convertsTo<ConvertsToDecimal>();
        public static SystemFunction<ConvertsToInteger> ConvertsToInteger = convertsTo<ConvertsToInteger>();
        public static SystemFunction<ConvertsToLong> ConvertsToLong = convertsTo<ConvertsToLong>();
        public static SystemFunction<ConvertsToQuantity> ConvertsToQuantity = convertsTo<ConvertsToQuantity>();
        public static SystemFunction<ConvertsToRatio> ConvertsToRatio = convertsTo<ConvertsToRatio>();
        public static SystemFunction<ConvertsToString> ConvertsToString = convertsTo<ConvertsToString>();
        public static SystemFunction<ConvertsToTime> ConvertsToTime = convertsTo<ConvertsToTime>();
        public static SystemFunction<Count> Count = aggregate<Count>(T, IntegerType);
        public static SystemFunction<Date> Date = nary<Date>(IntegerType, 3, 1, DateType);
        public static SystemFunction<DateFrom> DateFrom = unary<DateFrom>(DateTimeType, DateType);
        public static SystemFunction<Elm.DateTime> DateTime = nary<Elm.DateTime>(new[] { IntegerType, IntegerType, IntegerType, IntegerType, IntegerType, IntegerType, IntegerType, DecimalType }, 1, DateTimeType);
        // The FHIRPath method X.descendants(), and the same method under the spelling of the ELM schema, which names the
        // node Descendents. These are the only fluent functions here: they are always called like <any>.descendants().
        public static SystemFunction<Descendents> Descendants = unary<Descendents>(AnyType, AnyType.ToListType(), "descendants").MakeFluent();
        public static SystemFunction<Descendents> Descendents = unary<Descendents>(AnyType, AnyType.ToListType(), "descendents").MakeFluent();
        public static OverloadedFunctionDef DifferenceBetween = binaryWithPrecision<DifferenceBetween>(T, T, IntegerType)
            .ValidateWith(Validators.Validate)
            .For(T, DateType, DateTimeType, TimeType);
        public static SystemFunction<Distinct> Distinct = unary<Distinct>(T.ToListType(), T.ToListType());
        public static OverloadedFunctionDef Divide = binary<Divide>(T, T, T).For(T, DecimalType, QuantityType);
        public static OverloadedFunctionDef DurationBetween = binaryWithPrecision<DurationBetween>(T, T, IntegerType)
            .ValidateWith(Validators.Validate)
            .For(T, DateType, DateTimeType, TimeType);
        public static SystemFunction<End> End = unary<End>(T.ToIntervalType(), T);
        public static SystemFunction<Ends> Ends = binaryWithPrecision<Ends>(T.ToIntervalType(), T.ToIntervalType(), BooleanType);
        public static SystemFunction<EndsWith> EndsWith = binary<EndsWith>(StringType, StringType, BooleanType);
        public static OverloadedFunctionDef Equal = binary<Equal>(T, T, BooleanType).WithListAndIntervalVariants(T);
        public static OverloadedFunctionDef Equivalent = binary<Equivalent>(T, T, BooleanType).WithListAndIntervalVariants(T);
        public static OverloadedFunctionDef Except = binary<Except>(T.ToIntervalType(), T.ToIntervalType(), T.ToIntervalType()).For(T, IntervalPointTypes.ToArray())
            .Combine(binary<Except>(T.ToListType(), T.ToListType(), T.ToListType()));
        public static SystemFunction<Exists> Exists = unary<Exists>(T.ToListType(), BooleanType);
        public static SystemFunction<Exp> Exp = unary<Exp>(DecimalType, DecimalType);
        public static OverloadedFunctionDef Expand = OverloadedFunctionDef.Create(
            binary<Expand>(T.ToIntervalType().ToListType(), QuantityType, T.ToIntervalType().ToListType())
                .For(T, IntegerType, LongType, DecimalType, QuantityType, DateType, DateTimeType, TimeType),
            binary<Expand>(T.ToIntervalType(), QuantityType, T.ToListType())
                .For(T, IntegerType, LongType, DecimalType, QuantityType, DateType, DateTimeType, TimeType));
        public static SystemFunction<First> First = unary<First>(T.ToListType(), T);
        public static SystemFunction<Flatten> Flatten = unary<Flatten>(T.ToListType().ToListType(), T.ToListType(),
            invoker: Invokers.Flatten);
        public static SystemFunction<Floor> Floor = unary<Floor>(DecimalType, IntegerType);
        public static SystemFunction<GeometricMean> GeometricMean = aggregate<GeometricMean>(DecimalType, DecimalType);
        public static OverloadedFunctionDef HighBoundary = binary<HighBoundary>(T, IntegerType, T).For(T, DecimalType, DateType, DateTimeType, TimeType);
        public static SystemFunction<Implies> Implies = binary<Implies>(BooleanType, BooleanType, BooleanType);
        public static OverloadedFunctionDef In = binaryWithPrecision<In>(T, T.ToIntervalType(), BooleanType).For(T, OrderedTypes.ToArray())
            .Combine(binary<In>(T, T.ToListType(), BooleanType));
        // In and ProperIn for an untyped null and an interval of Any, such as Interval[null, null], which fit all the
        // overloads per point type equally well: here the point type is Any, and neither operand is cast.
        [OperatorOnly]
        public static SystemFunction<In> InAnyInterval = binaryWithPrecision<In>(T, T.ToIntervalType(), BooleanType);
        public static OverloadedFunctionDef IncludedIn = OverloadedFunctionDef.Create(binary<IncludedIn>(T.ToListType(), T.ToListType(), BooleanType), binaryWithPrecision<IncludedIn>(T.ToIntervalType(), T.ToIntervalType(), BooleanType));
        public static OverloadedFunctionDef Includes = OverloadedFunctionDef.Create(
            binary<Contains>(T.ToListType(), T, BooleanType, nameof(Elm.Includes)),
            binary<Includes>(T.ToListType(), T.ToListType(), BooleanType),
            binaryWithPrecision<Contains>(T.ToIntervalType(), T, BooleanType, nameof(Elm.Includes)),
            binaryWithPrecision<Includes>(T.ToIntervalType(), T.ToIntervalType(), BooleanType));
        public static SystemFunction<Indexer> Indexer = binary<Indexer>(StringType, IntegerType, StringType);
        public static SystemFunction<IndexOf> IndexOf = binary<IndexOf>(T.ToListType(), T, IntegerType);
        public static OverloadedFunctionDef ToLong = unary<ToLong>(T, LongType).For(T, BooleanType, IntegerType, StringType);
        public static OverloadedFunctionDef Intersect = binary<Intersect>(T.ToIntervalType(), T.ToIntervalType(), T.ToIntervalType()).For(T, IntervalPointTypes.ToArray())
            .Combine(binary<Intersect>(T.ToListType(), T.ToListType(), T.ToListType()));
        [OperatorOnly]
        public static OverloadedFunctionDef Interval = nary<Interval>(new TypeSpecifier[] { T, T, BooleanType, BooleanType, }, 4, T.ToIntervalType())
            .For(T, IntegerType, LongType, DecimalType, QuantityType, DateType, DateTimeType, TimeType);
        public static OverloadedFunctionDef InValueSet = binary<InValueSet>(T, ValueSetType, BooleanType).For(T, StringType, CodeType, ConceptType);
        public static SystemFunction<IsFalse> IsFalse = unary<IsFalse>(BooleanType, BooleanType);
        public static SystemFunction<IsNull> IsNull = unary<IsNull>(AnyType, BooleanType);
        public static SystemFunction<IsTrue> IsTrue = unary<IsTrue>(BooleanType, BooleanType);
        public static OverloadedFunctionDef Greater = binary<Greater>(T, T, BooleanType).For(T, OrderedTypes.ToArray());
        public static OverloadedFunctionDef GreaterOrEqual = binary<GreaterOrEqual>(T, T, BooleanType).For(T, OrderedTypes.ToArray());
        public static SystemFunction<Last> Last = unary<Last>(T.ToListType(), T);
        public static SystemFunction<LastPositionOf> LastPositionOf = binary<LastPositionOf>(StringType, StringType, IntegerType);
        public static OverloadedFunctionDef Length = unary<Length>(T.ToListType(), IntegerType)
            .Combine(unary<Length>(StringType, IntegerType));
        public static OverloadedFunctionDef Less = binary<Less>(T, T, BooleanType).For(T, OrderedTypes.ToArray());
        public static OverloadedFunctionDef LessOrEqual = binary<LessOrEqual>(T, T, BooleanType).For(T, OrderedTypes.ToArray());
        public static SystemFunction<Ln> Ln = unary<Ln>(DecimalType, DecimalType);
        public static SystemFunction<Log> Log = binary<Log>(DecimalType, DecimalType, DecimalType);
        public static SystemFunction<Lower> Lower = unary<Lower>(StringType, StringType);
        public static OverloadedFunctionDef LowBoundary = binary<LowBoundary>(T, IntegerType, T).For(T, DecimalType, DateType, DateTimeType, TimeType);
        public static SystemFunction<Matches> Matches = binary<Matches>(StringType, StringType, BooleanType);
        public static OverloadedFunctionDef Max = aggregate<Max>(T, T).For(T, IntegerType, LongType, DecimalType, QuantityType, DateType, DateTimeType, TimeType, StringType);
        public static OverloadedFunctionDef Median = aggregate<Median>(T, T).For(T, DecimalType, QuantityType);
        public static SystemFunction<Meets> Meets = binaryWithPrecision<Meets>(T.ToIntervalType(), T.ToIntervalType(), BooleanType);
        public static SystemFunction<MeetsAfter> MeetsAfter = binaryWithPrecision<MeetsAfter>(T.ToIntervalType(), T.ToIntervalType(), BooleanType);
        public static SystemFunction<MeetsBefore> MeetsBefore = binaryWithPrecision<MeetsBefore>(T.ToIntervalType(), T.ToIntervalType(), BooleanType);
        public static OverloadedFunctionDef Message = nary<Message>(new TypeSpecifier[] { T, BooleanType, StringType, StringType, StringType }, 5, T)
            .Combine(
                nary<Message>(new TypeSpecifier[] { T.ToListType(), BooleanType, StringType, StringType, StringType }, 5, T.ToListType()),
                nary<Message>(new TypeSpecifier[] { T.ToIntervalType(), BooleanType, StringType, StringType, StringType }, 5, T.ToIntervalType()));
        public static OverloadedFunctionDef Min = aggregate<Min>(T, T).For(T, IntegerType, LongType, DecimalType, QuantityType, DateType, DateTimeType, TimeType, StringType);
        public static SystemFunction<Mode> Mode = aggregate<Mode>(T, T);
        public static OverloadedFunctionDef Modulo = binary<Modulo>(T, T, T).For(T, NumericTypes);
        public static OverloadedFunctionDef Multiply = binary<Multiply>(T, T, T).For(T, NumericTypes);
        public static SystemFunction<Not> Not = unary<Not>(BooleanType, BooleanType);
        public static SystemFunction<Now> Now = nullary<Now>(DateTimeType);
        [OperatorOnly]
        public static OverloadedFunctionDef NotEqual = binary<NotEqual>(T, T, BooleanType).WithListAndIntervalVariants(T);
        public static SystemFunction<Or> Or = binary<Or>(BooleanType, BooleanType, BooleanType);
        public static SystemFunction<Overlaps> Overlaps = binaryWithPrecision<Overlaps>(T.ToIntervalType(), T.ToIntervalType(), BooleanType);
        public static SystemFunction<OverlapsAfter> OverlapsAfter = binaryWithPrecision<OverlapsAfter>(T.ToIntervalType(), T.ToIntervalType(), BooleanType);
        public static SystemFunction<OverlapsBefore> OverlapsBefore = binaryWithPrecision<OverlapsBefore>(T.ToIntervalType(), T.ToIntervalType(), BooleanType);
        public static SystemFunction<PointFrom> PointFrom = unary<PointFrom>(T.ToIntervalType(), T);
        public static OverloadedFunctionDef PopulationStdDev = aggregate<PopulationStdDev>(T, T).For(T, DecimalType, QuantityType);
        public static OverloadedFunctionDef PopulationVariance = aggregate<PopulationVariance>(T, T).For(T, DecimalType, QuantityType);
        public static SystemFunction<PositionOf> PositionOf = binary<PositionOf>(StringType, StringType, IntegerType);
        public static OverloadedFunctionDef Power = binary<Power>(T, T, DecimalType).For(T, IntegerType, LongType, DecimalType);
        public static OverloadedFunctionDef Precision = unary<Precision>(T, IntegerType).For(T, DecimalType, DateType, DateTimeType, TimeType);
        public static SystemFunction<Predecessor> Predecessor = unary<Predecessor>(T, T);
        public static OverloadedFunctionDef Product = aggregate<Product>(T, T).For(T, IntegerType, LongType, DecimalType, QuantityType);
        [OperatorOnly]
        public static OverloadedFunctionDef ProperBetween = nary<ProperBetween>(new[] { T, T, T }, 3, BooleanType).For(T, OrderedTypes.ToArray());
        public static OverloadedFunctionDef ProperIn = binaryWithPrecision<ProperIn>(T, T.ToIntervalType(), BooleanType).For(T, OrderedTypes.ToArray())
            .Combine(binaryWithPrecision<ProperIn>(T, T.ToListType(), BooleanType));
        // See InAnyInterval. The ELM-to-C# backend has no properly in with a precision for a point of type Any, so this has none.
        [OperatorOnly]
        public static SystemFunction<ProperIn> ProperInAnyInterval = binary<ProperIn>(T, T.ToIntervalType(), BooleanType);
        public static OverloadedFunctionDef ProperIncludedIn = OverloadedFunctionDef.Create(binary<ProperIncludedIn>(T.ToListType(), T.ToListType(), BooleanType), binaryWithPrecision<ProperIncludedIn>(T.ToIntervalType(), T.ToIntervalType(), BooleanType));
        public static OverloadedFunctionDef ProperIncludes = OverloadedFunctionDef.Create(
            binary<ProperContains>(T.ToListType(), T, BooleanType, nameof(Elm.ProperIncludes)),
            binary<ProperIncludes>(T.ToListType(), T.ToListType(), BooleanType),
            binaryWithPrecision<ProperContains>(T.ToIntervalType(), T, BooleanType, nameof(Elm.ProperIncludes)),
            binaryWithPrecision<ProperIncludes>(T.ToIntervalType(), T.ToIntervalType(), BooleanType));
        public static SystemFunction<ReplaceMatches> ReplaceMatches = nary<ReplaceMatches>(new[] { StringType, StringType, StringType }, 3, StringType);
        public static SystemFunction<Round> Round = nary<Round>(new[] { DecimalType, IntegerType }, 1, DecimalType);
        public static OverloadedFunctionDef SameAs = binaryWithPrecision<SameAs>(T, T, BooleanType).For(T, DateType, DateTimeType, TimeType)
            .Combine(binaryWithPrecision<SameAs>(T.ToIntervalType(), T.ToIntervalType(), BooleanType));
        public static OverloadedFunctionDef SameOrAfter = binaryWithPrecision<SameOrAfter>(T, T, BooleanType).For(T, DateType, DateTimeType, TimeType)
            .Combine(binaryWithPrecision<SameOrAfter>(T.ToIntervalType(), T.ToIntervalType(), BooleanType));
        public static OverloadedFunctionDef SameOrBefore = binaryWithPrecision<SameOrBefore>(T, T, BooleanType).For(T, DateType, DateTimeType, TimeType)
            .Combine(binaryWithPrecision<SameOrBefore>(T.ToIntervalType(), T.ToIntervalType(), BooleanType));
        public static OverloadedFunctionDef Before = binaryWithPrecision<Before>(T, T, BooleanType).For(T, DateType, DateTimeType, TimeType)
            .Combine(binaryWithPrecision<Before>(T.ToIntervalType(), T.ToIntervalType(), BooleanType))
            .Combine(binaryWithPrecision<Before>(T, T.ToIntervalType(), BooleanType).For(T, IntervalPointTypes.ToArray()))
            .Combine(binaryWithPrecision<Before>(T.ToIntervalType(), T, BooleanType).For(T, IntervalPointTypes.ToArray()));
        public static OverloadedFunctionDef After = binaryWithPrecision<After>(T, T, BooleanType).For(T, DateType, DateTimeType, TimeType)
            .Combine(binaryWithPrecision<After>(T.ToIntervalType(), T.ToIntervalType(), BooleanType))
            .Combine(binaryWithPrecision<After>(T, T.ToIntervalType(), BooleanType).For(T, IntervalPointTypes.ToArray()))
            .Combine(binaryWithPrecision<After>(T.ToIntervalType(), T, BooleanType).For(T, IntervalPointTypes.ToArray()));
        public static SystemFunction<SingletonFrom> SingletonFrom = unary<SingletonFrom>(T.ToListType(), T);
        public static SystemFunction<Size> Size = unary<Size>(T.ToIntervalType(), T);
        public static SystemFunction<Slice> Skip = binary<Slice>(T.ToListType(), IntegerType, T.ToListType(), "Skip");
        public static SystemFunction<Split> Split = binary<Split>(StringType, StringType, StringType.ToListType());
        public static SystemFunction<SplitOnMatches> SplitOnMatches = binary<SplitOnMatches>(StringType, StringType, StringType.ToListType());
        public static SystemFunction<Start> Start = unary<Start>(T.ToIntervalType(), T);
        public static SystemFunction<Starts> Starts = binaryWithPrecision<Starts>(T.ToIntervalType(), T.ToIntervalType(), BooleanType);

        public static SystemFunction<StartsWith> StartsWith = binary<StartsWith>(StringType, StringType, BooleanType);
        public static OverloadedFunctionDef StdDev = aggregate<StdDev>(T, T).For(T, DecimalType, QuantityType);
        public static SystemFunction<Substring> Substring = nary<Substring>(new[] { StringType, IntegerType, IntegerType }, 2, StringType);
        public static OverloadedFunctionDef Subtract = binary<Subtract>(T, T, T).For(T, NumericTypes).Combine(binary<Subtract>(T, QuantityType, T).For(T, DateType, DateTimeType, TimeType));
        public static SystemFunction<Successor> Successor = unary<Successor>(T, T);
        public static OverloadedFunctionDef Sum = aggregate<Sum>(T, T).For(T, NumericTypes);
        public static SystemFunction<Slice> Take = binary<Slice>(T.ToListType(), IntegerType, T.ToListType(), "Take");
        public static SystemFunction<Slice> Tail = unary<Slice>(T.ToListType(), T.ToListType(), "Tail");
        public static SystemFunction<Time> Time = nary<Time>(IntegerType, 4, 1, TimeType);
        public static OverloadedFunctionDef TimeComponent = unaryWithPrecision<DateTimeComponentFrom>(T, IntegerType)
            .ValidateWith(Validators.Validate)
            .For(T, DateType, DateTimeType, TimeType);
        public static SystemFunction<TimeFrom> TimeFrom = unary<TimeFrom>(DateTimeType, TimeType);
        public static SystemFunction<TimezoneOffsetFrom> TimezoneOffsetFrom = unary<TimezoneOffsetFrom>(DateTimeType, DecimalType);
        public static SystemFunction<TimeOfDay> TimeOfDay = nullary<TimeOfDay>(TimeType);
        public static OverloadedFunctionDef ToBoolean = unary<ToBoolean>(T, BooleanType).For(T, IntegerType, LongType, DecimalType, StringType);
        public static SystemFunction<ToChars> ToChars = unary<ToChars>(StringType, StringType.ToListType());
        public static OverloadedFunctionDef ToConcept = unary<ToConcept>(T, ConceptType).For(T, CodeType, CodeType.ToListType());
        public static OverloadedFunctionDef ToDate = unary<ToDate>(T, DateType).For(T, DateTimeType, StringType);
        public static OverloadedFunctionDef ToDateTime = unary<ToDateTime>(T, DateTimeType).For(T, DateType, StringType);
        public static OverloadedFunctionDef ToDecimal = unary<ToDecimal>(T, DecimalType).For(T,BooleanType, StringType);
        public static OverloadedFunctionDef ToInteger = unary<ToInteger>(T, IntegerType).For(T, BooleanType, StringType, LongType);
        public static SystemFunction<Today> Today = nullary<Today>(DateType);
        public static OverloadedFunctionDef ToQuantity = unary<ToQuantity>(T, QuantityType).For(T, DecimalType, IntegerType, RatioType, StringType);
        public static SystemFunction<ToRatio> ToRatio = unary<ToRatio>(StringType, RatioType);
        public static OverloadedFunctionDef ToStringFunction = unary<ToString>(T, StringType).For(T, BooleanType, IntegerType, LongType, DecimalType, QuantityType, RatioType, DateType, DateTimeType, TimeType);
        public static SystemFunction<ToTime> ToTime = unary<ToTime>(StringType, TimeType);
        public static SystemFunction<Truncate> Truncate = unary<Truncate>(DecimalType, IntegerType);
        public static OverloadedFunctionDef TruncatedDivide = binary<TruncatedDivide>(T, T, T).For(T, NumericTypes);
        public static OverloadedFunctionDef Union = binary<Union>(T.ToIntervalType(), T.ToIntervalType(), T.ToIntervalType()).For(T, IntervalPointTypes.ToArray())
            .Combine(binary<Union>(T.ToListType(), T.ToListType(), T.ToListType()));
        public static SystemFunction<Upper> Upper = unary<Upper>(StringType, StringType);
        public static OverloadedFunctionDef Variance = aggregate<Variance>(T, T).For(T, DecimalType, QuantityType);
        public static SystemFunction<Width> Width = unary<Width>(T.ToIntervalType(), T);
        public static SystemFunction<Xor> Xor = binary<Xor>(BooleanType, BooleanType, BooleanType);

    }

    internal static class Validators
    {
        internal static void Validate(DifferenceBetween db) => db
            .HasSameOperandTypes()
            .HasValidPrecision(db.operand[0].resultTypeSpecifier, db.precisionSpecified, db.precision);
        internal static void Validate(DurationBetween db) => db
            .HasSameOperandTypes()
            .HasValidPrecision(db.operand[0].resultTypeSpecifier, db.precisionSpecified, db.precision);

        internal static void Validate(DateTimeComponentFrom dtc) =>
            dtc.HasValidPrecision(dtc.operand.resultTypeSpecifier, dtc.precisionSpecified, dtc.precision);

        public static T HasSameOperandTypes<T>(this T element) where T : Element =>
            element switch
            {
                BinaryExpression be when be.operand[0].resultTypeSpecifier != be.operand[1].resultTypeSpecifier => element.AddError("Both operands must have the same type."),
                TernaryExpression te when te.operand.Distinct().Count() > 1 => element.AddError("Both operands must have the same type."),
                _ => element
            };

        public static T HasValidPrecision<T>(this T element, TypeSpecifier operandType, bool precisionSpecified, DateTimePrecision precision)
            where T : Element
        {
            if (precisionSpecified)
            {
                // For Date values, precision must be one of: years, months, weeks, or days.
                if (operandType == DateType && precision > DateTimePrecision.Day)
                    element.AddError("For Date values, precision must be one of: years, months, weeks, or days.");
                else if (operandType == TimeType && precision < DateTimePrecision.Hour)
                    element.AddError("For Time values, precision must be one of: hours, minutes, seconds, or milliseconds.");
            }
            return element;
        }
    }

    internal static class Invokers
    {
        // The AgeIn… operators are the CalculateAgeIn… operators on the birth date of the patient, which comes first in args.
        // From Year to Day precision, the birth date is read as the type of the argument after its own conversion, a Date or a DateTime.
        public static Expression AgeInYearsAt(InvocationBuilder builder, Expression[] args) =>
            calculateAgeAt(builder, SystemLibrary.AgeInYearsAt, SystemLibrary.CalculateAgeInYearsAt, args);
        public static Expression AgeInMonthsAt(InvocationBuilder builder, Expression[] args) =>
            calculateAgeAt(builder, SystemLibrary.AgeInMonthsAt, SystemLibrary.CalculateAgeInMonthsAt, args);
        public static Expression AgeInWeeksAt(InvocationBuilder builder, Expression[] args) =>
            calculateAgeAt(builder, SystemLibrary.AgeInWeeksAt, SystemLibrary.CalculateAgeInWeeksAt, args);
        public static Expression AgeInDaysAt(InvocationBuilder builder, Expression[] args) =>
            calculateAgeAt(builder, SystemLibrary.AgeInDaysAt, SystemLibrary.CalculateAgeInDaysAt, args);
        public static Expression AgeInHoursAt(InvocationBuilder builder, Expression[] args) =>
            builder.Invoke(SystemLibrary.CalculateAgeInHoursAt, args);
        public static Expression AgeInMinutesAt(InvocationBuilder builder, Expression[] args) =>
            builder.Invoke(SystemLibrary.CalculateAgeInMinutesAt, args);
        public static Expression AgeInSecondsAt(InvocationBuilder builder, Expression[] args) =>
            builder.Invoke(SystemLibrary.CalculateAgeInSecondsAt, args);
        // At Year and Month precision the birth date is a Date (09-b, Age).
        public static Expression AgeInYears(InvocationBuilder builder, Expression[] args) =>
            calculateAge(builder, SystemLibrary.CalculateAgeInYears, args, DateType);
        public static Expression AgeInMonths(InvocationBuilder builder, Expression[] args) =>
            calculateAge(builder, SystemLibrary.CalculateAgeInMonths, args, DateType);
        // Below Month precision the birth date is a DateTime and the age is counted to Now().
        public static Expression AgeInWeeks(InvocationBuilder builder, Expression[] args) =>
            builder.Invoke(SystemLibrary.CalculateAgeInWeeksOfDateTime, args);
        public static Expression AgeInDays(InvocationBuilder builder, Expression[] args) =>
            builder.Invoke(SystemLibrary.CalculateAgeInDaysOfDateTime, args);
        public static Expression AgeInHours(InvocationBuilder builder, Expression[] args) =>
            builder.Invoke(SystemLibrary.CalculateAgeInHours, args);
        public static Expression AgeInMinutes(InvocationBuilder builder, Expression[] args) =>
            builder.Invoke(SystemLibrary.CalculateAgeInMinutes, args);
        public static Expression AgeInSeconds(InvocationBuilder builder, Expression[] args) =>
            builder.Invoke(SystemLibrary.CalculateAgeInSeconds, args);

        // An AgeIn…At operator, ageAt, invoked as the CalculateAgeIn…At operator calculate. The argument, the second of
        // args, is converted first, whatever the type of the birth date, and the birth date is then read as the type of
        // the converted argument: at a FHIR.date, as a Date.
        private static Expression calculateAgeAt(InvocationBuilder builder, OverloadedFunctionDef ageAt, OverloadedFunctionDef calculate, Expression[] args)
        {
            if (args is not [_, var argument]
                || builder.MatchSignature(ageAt, argument) is not { Compatible: true, Arguments: [var converted] })
                return builder.Invoke(calculate, args);
            return calculateAge(builder, calculate, [args[0], converted.Result], converted.Result.resultTypeSpecifier);
        }

        /// <summary>
        /// Invokes the overload of the <c>CalculateAgeIn…</c> operator <paramref name="calculate"/> that takes
        /// <paramref name="type"/>, a <c>Date</c> or a <c>DateTime</c>, on <paramref name="args"/>, the first of which is
        /// the birth date. The birth date is converted to that type as the reference translator converts it: implicitly,
        /// by a conversion function of its model included, or explicitly from a <c>String</c>, or from a <c>DateTime</c>
        /// to a <c>Date</c>. A type derived from a System type converts as that type does. A birth date that does not
        /// convert to that type is an error, whatever other type it converts to.
        /// </summary>
        private static Expression calculateAge(InvocationBuilder builder, OverloadedFunctionDef calculate, Expression[] args, TypeSpecifier type)
        {
            var birthDate = args[0];
            var from = birthDate.resultTypeSpecifier;
            // A choice, or an Any, that can be read as a Date and as a DateTime equally well, with nothing else to decide, is
            // reported as ambiguous: a cast to one reads a value of the other as null. The untyped birth date of an
            // element that was reported as not found is cast.
            if ((from is ChoiceTypeSpecifier || (from == AnyType && birthDate.GetErrors().Length == 0))
                && builder.MatchSignature(calculate, args).IsAmbiguous)
                return builder.Invoke(calculate, args);

            if (builder.CoercionProvider.GetCoercionCost(from, type) == CoercionCost.Incompatible
                && new[] { StringType, DateType, DateTimeType }.Any(convertible => builder.CoercionProvider.IsSubtype(from, convertible)))
                birthDate = builder.Invoke(type == DateType ? SystemLibrary.ToDate : SystemLibrary.ToDateTime, birthDate)
                    .WithLocator(birthDate.locator);

            // Only the overload for the type is invoked: a model type that converts only to the other of Date and DateTime
            // is not converted twice, nor compared as that other type.
            var overload = calculate.Functions.OfType<SystemFunction>().Single(function => function.operand[0].operandTypeSpecifier == type);
            return builder.Invoke(overload, [birthDate, .. args[1..]]);
        }

        /// <summary>
        /// Invokes a ConvertsTo* operator. An argument of a model type is converted to the System value its model
        /// converts it to implicitly before the operator tests it, because the operator recognizes System values
        /// only and nothing converts an argument that matches <c>Any</c> as it is. A model value that has no System
        /// value does not convert, so the result for it is false, and null only for a null argument. A model
        /// conversion that reports a value with a <c>Message</c> of severity <c>Error</c>, as
        /// <c>FHIRHelpers.ToQuantity</c> does for a quantity outside UCUM, stops the evaluation before the operator
        /// tests anything.
        /// </summary>
        public static Expression ConvertsTo(SystemFunction function, InvocationBuilder builder, Expression[] args)
        {
            if (args is not [var argument])
                return builder.Invoke(function, args);

            // The argument is read several times below, so anything but a reference is bound to an alias first.
            // The alias is named after the operator, so that it does not redefine an alias or let of the CQL
            // around the call: the compiler compares these names without the leading '$'.
            var alias = $"$argumentOf{function.name}";
            Expression value = argument is OperandRef or AliasRef or QueryLetRef
                ? argument
                : new AliasRef { name = alias, locator = argument.locator }.WithResultType(argument.resultTypeSpecifier);
            var converted = builder.CoercionProvider.ConvertModelValueToSystemValue(value);
            if (ReferenceEquals(converted, value))
                return builder.Invoke(function, args);

            var test = new If
            {
                condition = new IsNull { operand = value, locator = argument.locator }.WithResultType(BooleanType),
                then = builder.ElmFactory.Null(BooleanType),
                @else = builder.Invoke(SystemLibrary.Coalesce, builder.Invoke(function, converted), builder.ElmFactory.Literal(false)),
                locator = argument.locator,
            }.WithResultType(BooleanType);
            if (ReferenceEquals(value, argument))
                return test;
            return new Query
            {
                source = [new AliasedQuerySource { alias = alias, expression = argument }.WithResultType(argument.resultTypeSpecifier)],
                @return = new ReturnClause { distinct = false, expression = test },
                locator = argument.locator,
            }.WithResultType(BooleanType);
        }

        public static Expression Flatten(InvocationBuilder builder, Expression[] args)
        {
            var operand = args[0];
            // there is special logic for handling a List<ValueSet>
            if (operand.resultTypeSpecifier == ValueSetType.ToListType())
            {
                var result = builder.CoercionProvider.Coerce(operand, CodeType.ToListType().ToListType());
                if (!result.Success)
                    throw new InvalidOperationException($"Coercion provider declined to convert List<ValueSet> to List<List<Code>>");
                return builder.Invoke(SystemLibrary.Flatten, result.Result);
            }
            return builder.Invoke(SystemLibrary.Flatten, operand);
        }
    }
}
