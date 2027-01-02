/*
 * Copyright (c) 2027, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Hl7.Cql.Fhir;
using Hl7.Cql.Operators;
using Hl7.Cql.Primitives;

namespace CoreTests;

/// <summary>
/// <see cref="ICqlOperators.Is{T}"/>, <see cref="ICqlOperators.AsList{T}"/> and
/// <see cref="ICqlOperators.CastAsList{T}"/> for lists whose .NET type is not the list type they are tested for or
/// cast to, as the list of a List&lt;Any&gt; or a List&lt;Choice&lt;Integer, String&gt;&gt; is.
/// </summary>
[TestClass]
public class ListTypeOperatorTests
{
    private static ICqlOperators Operators => FhirCqlContext.WithDataSource().Operators;

    [TestMethod]
    public void Is_AListOfObjectsThatAreIntegers_IsAListOfInteger()
    {
        Operators.Is<IEnumerable<int?>>(new object?[] { 1, 2 }).Should().BeTrue();
        Operators.Is<IEnumerable<int?>>(new object?[] { 1, null }).Should().BeTrue();
        Operators.Is<IEnumerable<string>>(new object?[] { 1, 2 }).Should().BeFalse();
        Operators.Is<IEnumerable<int?>>(new object?[] { 1, "a" }).Should().BeFalse();
    }

    [TestMethod]
    public void Is_AListWithoutAnElementThatIsNotNull_IsOnlyAListOfAny()
    {
        Operators.Is<IEnumerable<int?>>(new int?[0]).Should().BeFalse();
        Operators.Is<IEnumerable<int?>>(new int?[] { null }).Should().BeFalse();
        Operators.Is<IEnumerable<int?>>(new object?[] { null }).Should().BeFalse();
        Operators.Is<IEnumerable<object>>(new int?[0]).Should().BeTrue();
        Operators.Is<IEnumerable<object>>(new object?[] { null }).Should().BeTrue();
    }

    [TestMethod]
    public void Is_AListOfLists_TestsTheElementsOfEachList()
    {
        Operators.Is<IEnumerable<IEnumerable<int?>>>(new object?[] { new object?[] { 1 }, new int?[] { 2 } }).Should().BeTrue();
        Operators.Is<IEnumerable<IEnumerable<int?>>>(new object?[] { new object?[] { 1 }, new int?[0] }).Should().BeFalse();
        Operators.Is<IEnumerable<IEnumerable<object>>>(new object?[] { new object?[] { 1 }, new int?[0] }).Should().BeTrue();
        Operators.Is<IEnumerable<IEnumerable<object>>>(new IEnumerable<int?>[0]).Should().BeFalse();
    }

    [TestMethod]
    public void Is_AListOfIntervals_AppliesTheSubtypeRulesToEachElement()
    {
        var interval = new CqlInterval<int?>(1, 2, true, true);

        Operators.Is<IEnumerable<CqlInterval<int?>>>(new object?[] { interval, null }).Should().BeTrue();
        Operators.Is<IEnumerable<CqlInterval<object>>>(new object?[] { interval }).Should().BeTrue();
        Operators.Is<IEnumerable<CqlInterval<decimal?>>>(new object?[] { interval }).Should().BeFalse();
    }

    [TestMethod]
    public void Is_AValueThatIsNotAList_IsNotAList()
    {
        Operators.Is<IEnumerable<int?>>(5).Should().BeFalse();
        Operators.Is<IEnumerable<string>>("abc").Should().BeFalse();
        Operators.Is<IEnumerable<int?>>(null).Should().BeFalse();
    }

    [TestMethod]
    public void AsList_AListOfTheElementType_IsThatList()
    {
        var list = new int?[] { 1, null };

        Operators.AsList<int?>(list).Should().BeSameAs(list);
        Operators.CastAsList<int?>(list).Should().BeSameAs(list);
    }

    [TestMethod]
    public void AsList_AListOfObjectsOfTheElementType_IsAListOfTheElementType()
    {
        Operators.AsList<int?>(new object?[] { 1, null, 2 }).Should().Equal(1, null, 2);
        Operators.AsList<string>(new object?[] { "a", null }).Should().Equal("a", null);
        Operators.CastAsList<int?>(new object?[] { 1, 2 }).Should().Equal(1, 2);
    }

    [TestMethod]
    public void AsList_AListWithoutAnElementThatIsNotNull_IsAListOfAnyElementType()
    {
        Operators.AsList<int?>(new object?[0]).Should().BeEmpty();
        Operators.AsList<int?>(new object?[] { null }).Should().Equal(new int?[] { null });
        Operators.AsList<string>(new int?[] { null, null }).Should().Equal(null, null);
        Operators.CastAsList<string>(new int?[0]).Should().BeEmpty();
    }

    [TestMethod]
    public void AsList_AListOfLists_ConvertsEachList()
    {
        var result = Operators.AsList<IEnumerable<int?>>(new object?[] { new object?[] { 1 }, new object?[0], null });

        result.Should().NotBeNull();
        var lists = result!.ToList();
        lists.Should().HaveCount(3);
        lists[0].Should().Equal(1);
        lists[1].Should().BeEmpty();
        lists[2].Should().BeNull();
    }

    [TestMethod]
    public void AsList_AListWithAnElementOfAnotherType_IsNull()
    {
        Operators.AsList<int?>(new object?[] { 1, "a" }).Should().BeNull();
        Operators.AsList<string>(new int?[] { 1 }).Should().BeNull();
        Operators.AsList<int?>(5).Should().BeNull();
        Operators.AsList<string>("abc").Should().BeNull();
        Operators.AsList<int?>(null).Should().BeNull();
    }

    [TestMethod]
    public void CastAsList_AListWithAnElementOfAnotherType_Fails()
    {
        var act = () => Operators.CastAsList<int?>(new object?[] { 1, "a" });

        act.Should().Throw<InvalidCastException>();
        Operators.CastAsList<int?>(null).Should().BeNull();
    }
}
