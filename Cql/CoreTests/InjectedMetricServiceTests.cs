/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

#nullable enable

using System.Diagnostics.CodeAnalysis;
using Hl7.Cql.Fhir;
using Hl7.Cql.Operators;
using Hl7.Cql.Primitives;
using IMetricService = global::Fhir.Metrics.IMetricService;
using UcumQuantity = (string value, string unit, string? codesystem);

namespace CoreTests;

/// <summary>
/// The operators leave every question about a unit to the metric service of the context: each calls the operation of
/// the service that has its name and gives the answer of the service as it is.
/// </summary>
[TestClass]
public class InjectedMetricServiceTests
{
    // Neither is a UCUM unit, so an answer can only come from the injected service.
    private static readonly CqlQuantity Left = new(3m, "apple");
    private static readonly CqlQuantity Right = new(2m, "pear");

    [TestMethod]
    [DataRow(nameof(IMetricService.TryAdd))]
    [DataRow(nameof(IMetricService.TrySubtract))]
    [DataRow(nameof(IMetricService.TryMultiply))]
    [DataRow(nameof(IMetricService.TryDivide))]
    [DataRow(nameof(IMetricService.TryTruncatedDivide))]
    [DataRow(nameof(IMetricService.TryModulo))]
    public void Arithmetic_GivesTheAnswerOfTheService(string operation)
    {
        var (service, operators) = Create();
        foreach (var (left, right) in new[] { (Left, Right), (Left, Left), (Left, new CqlQuantity(2m, "1")), (new CqlQuantity(2m, "1"), new CqlQuantity(2m, "1")) })
        {
            service.Calls.Clear();

            var result = calculate(left, right);

            result!.ToString().Should().Be("42.0 'fruit'");
            service.Calls.Should().Equal($"{operation} {left.value} {left.unit}, {right.value} {right.unit}");
        }

        CqlQuantity? calculate(CqlQuantity left, CqlQuantity right) =>
            operation switch
            {
                nameof(IMetricService.TryAdd)             => operators.Add(left, right),
                nameof(IMetricService.TrySubtract)        => operators.Subtract(left, right),
                nameof(IMetricService.TryMultiply)        => operators.Multiply(left, right),
                nameof(IMetricService.TryDivide)          => operators.Divide(left, right),
                nameof(IMetricService.TryTruncatedDivide) => operators.TruncatedDivide(left, right),
                _                                         => operators.Modulo(left, right),
            };
    }

    [TestMethod]
    public void Arithmetic_ServiceWithoutAnAnswer_GivesNull()
    {
        var (service, operators) = Create();
        service.Succeeds = false;

        operators.Add(Left, Right).Should().BeNull();
        operators.Subtract(Left, Left).Should().BeNull();
        operators.Multiply(Left, Right).Should().BeNull();
        operators.Divide(Left, Left).Should().BeNull();
        operators.TruncatedDivide(Left, Right).Should().BeNull();
        operators.Modulo(Left, Left).Should().BeNull();
    }

    [TestMethod]
    public void Convert_GivesTheAnswerOfTheService()
    {
        var (service, operators) = Create();

        operators.ConvertQuantity(Left, "pear")!.ToString().Should().Be("42.0 'pear'");
        operators.CanConvertQuantity(Left, "pear").Should().BeTrue();
        service.Calls.Should().Equal("TryConvertTo 3 apple, pear", "TryConvertTo 3 apple, pear");

        service.Succeeds = false;
        operators.ConvertQuantity(Left, "pear").Should().BeNull();
        operators.CanConvertQuantity(Left, "pear").Should().BeFalse();
    }

    [TestMethod]
    public void Comparison_GivesTheAnswerOfTheService()
    {
        var (service, operators) = Create();

        foreach (var order in new[] { -1, 0, 1 })
        {
            service.Order = order;
            operators.Equal(Left, Right).Should().Be(order == 0);
            operators.Less(Left, Right).Should().Be(order < 0);
            operators.Greater(Left, Right).Should().Be(order > 0);
        }

        service.Calls.Should().HaveCount(9).And.AllBe("TryCompare 3 apple, 2 pear");

        service.Succeeds = false;
        operators.Equal(Left, Right).Should().BeNull();
        operators.Less(Left, Right).Should().BeNull();
        operators.Equivalent(Left, Right).Should().BeFalse();
    }

    [TestMethod]
    public void HashCode_IsThatOfTheService()
    {
        var (service, operators) = Create();

        ((CqlOperators)operators).Comparer.GetHashCode(Left).Should().Be(4242);
        service.Calls.Should().Equal("TryGetHashCode 3 apple");
    }

    [TestMethod]
    public void RatioEquivalence_DividesAndComparesWithTheService()
    {
        var (service, operators) = Create();

        operators.Equivalent(new CqlRatio(Left, Right), new CqlRatio(Right, Left)).Should().BeTrue();
        service.Calls.Should().Equal("TryDivide 3 apple, 2 pear", "TryDivide 2 pear, 3 apple");
    }

    [TestMethod]
    public void Aggregates_CompareAndConvertWithTheService()
    {
        var (service, operators) = Create();
        service.Order = -1;

        operators.Sum([Left, Right])!.ToString().Should().Be("44.0 'pear'");
        service.Calls.Should().Contain("TryCompare 1 pear, 1 apple").And.Contain("TryConvertTo 3 apple, pear");
    }

    private static (FakeMetricService Service, ICqlOperators Operators) Create()
    {
        var service = new FakeMetricService();
        return (service, FhirCqlContext.WithDataSource(options: new FhirCqlContextOptions { MetricService = service }).Operators);
    }

    /// <summary>
    /// Answers every operation with the same made-up result and records the calls.
    /// </summary>
    private sealed class FakeMetricService : IMetricService
    {
        public List<string> Calls { get; } = [];
        public bool Succeeds { get; set; } = true;
        public int Order { get; set; }

        public bool IsValidUnit(string? unit) => false;

        public bool AreCommensurable(string? unit1, string? unit2) => false;

        public bool TryCanonicalize(UcumQuantity quantity, [NotNullWhen(true)] out UcumQuantity? canonical) => Answer("TryCanonicalize", quantity, null, "fruit", out canonical);

        public bool TryConvertTo(UcumQuantity quantity, string targetUnit, [NotNullWhen(true)] out UcumQuantity? converted) => Answer("TryConvertTo", quantity, targetUnit, targetUnit, out converted);

        public bool TryAdd(UcumQuantity quantity1, UcumQuantity quantity2, [NotNullWhen(true)] out UcumQuantity? result) => Answer("TryAdd", quantity1, Text(quantity2), "fruit", out result);

        public bool TrySubtract(UcumQuantity quantity1, UcumQuantity quantity2, [NotNullWhen(true)] out UcumQuantity? result) => Answer("TrySubtract", quantity1, Text(quantity2), "fruit", out result);

        public bool TryMultiply(UcumQuantity quantity1, UcumQuantity quantity2, [NotNullWhen(true)] out UcumQuantity? result) => Answer("TryMultiply", quantity1, Text(quantity2), "fruit", out result);

        public bool TryDivide(UcumQuantity quantity1, UcumQuantity quantity2, [NotNullWhen(true)] out UcumQuantity? result) => Answer("TryDivide", quantity1, Text(quantity2), "fruit", out result);

        public bool TryTruncatedDivide(UcumQuantity quantity1, UcumQuantity quantity2, [NotNullWhen(true)] out UcumQuantity? result) => Answer("TryTruncatedDivide", quantity1, Text(quantity2), "fruit", out result);

        public bool TryModulo(UcumQuantity quantity1, UcumQuantity quantity2, [NotNullWhen(true)] out UcumQuantity? result) => Answer("TryModulo", quantity1, Text(quantity2), "fruit", out result);

        public bool TryCompare(UcumQuantity quantity1, UcumQuantity quantity2, [NotNullWhen(true)] out int? result)
        {
            Calls.Add($"TryCompare {Text(quantity1)}, {Text(quantity2)}");
            result = Succeeds ? Order : null;
            return Succeeds;
        }

        public bool TryGetHashCode(UcumQuantity quantity, [NotNullWhen(true)] out int? hashCode)
        {
            Calls.Add($"TryGetHashCode {Text(quantity)}");
            hashCode = Succeeds ? 4242 : null;
            return Succeeds;
        }

        private static string Text(UcumQuantity quantity) => $"{quantity.value} {quantity.unit}";

        private bool Answer(string operation, UcumQuantity quantity, string? operand, string unit, [NotNullWhen(true)] out UcumQuantity? result)
        {
            Calls.Add(operand is null ? $"{operation} {Text(quantity)}" : $"{operation} {Text(quantity)}, {operand}");
            result = Succeeds ? ("42.0", unit, quantity.codesystem) : null;
            return Succeeds;
        }
    }
}
