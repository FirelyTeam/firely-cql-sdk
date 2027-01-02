using System;
using System.Linq;
using System.Collections.Generic;
using Hl7.Cql.Runtime;
using Hl7.Cql.Primitives;
using Hl7.Cql.Abstractions;
using Hl7.Cql.ValueSets;
using Hl7.Cql.Iso8601;
using System.Reflection;
using Hl7.Cql.Operators;
using Hl7.Fhir.Model;
using Range = Hl7.Fhir.Model.Range;
using Task = Hl7.Fhir.Model.Task;

[System.CodeDom.Compiler.GeneratedCode("Hl7.Cql.CodeGeneration.NET", "7.0.1.0")]
[CqlLibrary("RR23", "1.0.0")]
public partial class RR23_1_0_0 : ILibrary, ISingleton<RR23_1_0_0>
{
    #region ValueSets (2)

    [CqlValueSetDefinition("Injury due to falling rock", valueSetId: "http://moh.alpha.alp/ValueSet/DiagnosisInjuryDueToFallingRock", valueSetVersion: null)]
    public CqlValueSet Injury_due_to_falling_rock(CqlContext _) => _Injury_due_to_falling_rock;
    private static readonly CqlValueSet _Injury_due_to_falling_rock = new CqlValueSet("http://moh.alpha.alp/ValueSet/DiagnosisInjuryDueToFallingRock", null);

    [CqlValueSetDefinition("Roadrunners Syndrome Indicators", valueSetId: "http://moh.alpha.alp/ValueSet/DiagnosisRoadrunnerSyndrome", valueSetVersion: null)]
    public CqlValueSet Roadrunners_Syndrome_Indicators(CqlContext _) => _Roadrunners_Syndrome_Indicators;
    private static readonly CqlValueSet _Roadrunners_Syndrome_Indicators = new CqlValueSet("http://moh.alpha.alp/ValueSet/DiagnosisRoadrunnerSyndrome", null);

    #endregion ValueSets

    #region Codes (2)

    [CqlCodeDefinition("Tiny Umbrella", codeId: "U707", codeSystem: "http://acme.org/product-catalog")]
    public CqlCode Tiny_Umbrella(CqlContext _) => _Tiny_Umbrella;
    private static readonly CqlCode _Tiny_Umbrella = new CqlCode("U707", "http://acme.org/product-catalog");

    [CqlCodeDefinition("entered-in-error", codeId: "entered-in-error", codeSystem: "http://terminology.hl7.org/CodeSystem/condition-ver-status")]
    public CqlCode entered_in_error(CqlContext _) => _entered_in_error;
    private static readonly CqlCode _entered_in_error = new CqlCode("entered-in-error", "http://terminology.hl7.org/CodeSystem/condition-ver-status");

    #endregion Codes

    #region CodeSystems (2)

    [CqlCodeSystemDefinition("ACME Product Catalog", codeSystemId: "http://acme.org/product-catalog", codeSystemVersion: null)]
    public CqlCodeSystem ACME_Product_Catalog(CqlContext _) => _ACME_Product_Catalog;
    private static readonly CqlCodeSystem _ACME_Product_Catalog =
      new CqlCodeSystem("http://acme.org/product-catalog", null, [
          _Tiny_Umbrella]);

    [CqlCodeSystemDefinition("ConditionVerificationStatusCodes", codeSystemId: "http://terminology.hl7.org/CodeSystem/condition-ver-status", codeSystemVersion: null)]
    public CqlCodeSystem ConditionVerificationStatusCodes(CqlContext _) => _ConditionVerificationStatusCodes;
    private static readonly CqlCodeSystem _ConditionVerificationStatusCodes =
      new CqlCodeSystem("http://terminology.hl7.org/CodeSystem/condition-ver-status", null, [
          _entered_in_error]);

    #endregion CodeSystems

    #region Parameters (1)

    [CqlParameterDefinition("Measurement Period")]
    public object Measurement_Period(CqlContext context) =>
        context.GetOrCompute(_cacheIndex_Measurement_Period, Measurement_Period_Compute);

    private const long _cacheIndex_Measurement_Period = 3305136097504393406L;

    private object Measurement_Period_Compute(CqlContext context)
    {
        CqlDate a_ = context.Operators.Date(2023, 1, 1);
        CqlDate b_ = context.Operators.Date(2023, 12, 31);
        CqlInterval<CqlDate> c_ = context.Operators.Interval(a_, b_, true, true);
        object d_ = context.ResolveParameter("RR23-1.0.0", "Measurement Period", c_);
        return d_;
    }


    #endregion Parameters

    #region Functions and Expressions (4)

    [CqlExpressionDefinition("Patient")]
    public Patient Patient(CqlContext context) =>
        context.GetOrCompute(_cacheIndex_Patient, Patient_Compute);

    private const long _cacheIndex_Patient = -3348112132702101490L;

    private Patient Patient_Compute(CqlContext context)
    {
        IEnumerable<Patient> a_ = context.Operators.Retrieve<Patient>(new RetrieveParameters(default, default, default, "http://hl7.org/fhir/StructureDefinition/Patient"));
        Patient b_ = context.Operators.SingletonFrom<Patient>(a_);
        return b_;
    }


    [CqlExpressionDefinition("Injury due to falling rock within measurement period")]
    [CqlTag("description", "Conditions of type 'Injury due to falling rock' within the measurement period")]
    [CqlTag("fhirquery", "akin to Condition?code:in=http://moh.alpha.alp/ValueSet/DiagnosisInjuryDueToFallingRock&onset-date=sa[Period-start]&onset-date=eb[Period-end]")]
    [CqlTag("datarequirement", "\"code\",\"onset.ofType(DateTime)\",\"subject.ofType(Patient)\"]")]
    [CqlTag("coderequirement", "Condition.code http://moh.alpha.alp/ValueSet/DiagnosisInjuryDueToFallingRock")]
    public IEnumerable<Condition> Injury_due_to_falling_rock_within_measurement_period(CqlContext context) =>
        context.GetOrCompute(_cacheIndex_Injury_due_to_falling_rock_within_measurement_period, Injury_due_to_falling_rock_within_measurement_period_Compute);

    private const long _cacheIndex_Injury_due_to_falling_rock_within_measurement_period = 6330377113132342568L;

    private IEnumerable<Condition> Injury_due_to_falling_rock_within_measurement_period_Compute(CqlContext context)
    {
        CqlValueSet a_ = this.Injury_due_to_falling_rock(context);
        IEnumerable<Condition> b_ = context.Operators.Retrieve<Condition>(new RetrieveParameters(default, a_, default, "http://hl7.org/fhir/StructureDefinition/Condition"));

        bool? c_(Condition C) {
            DataType f_ = C?.Onset;
            object j_ = f_ switch
            {
                FhirDateTime g_ => context.Operators.Convert<CqlDateTime>(g_),
                Age h_ => h_.ValueElement,
                FhirString i_ => i_.Value,
                _ => null,
            };
            object k_ = this.Measurement_Period(context);
            CqlDate l_ = ((CqlInterval<CqlDate>)k_)?.low;
            CqlDateTime m_ = context.Operators.ConvertDateToDateTime(l_);
            CqlDate n_ = ((CqlInterval<CqlDate>)k_)?.high;
            CqlDateTime o_ = context.Operators.ConvertDateToDateTime(n_);
            bool? p_ = ((CqlInterval<CqlDate>)k_)?.lowClosed;
            bool? q_ = ((CqlInterval<CqlDate>)k_)?.highClosed;
            CqlInterval<CqlDateTime> r_ = context.Operators.Interval(m_, o_, p_, q_);
            bool? s_ = context.Operators.In<CqlDateTime>(j_ as CqlDateTime, r_, (string)default);
            return s_;
        }

        IEnumerable<Condition> d_ = context.Operators.Where<Condition>(b_, c_);
        IEnumerable<Condition> e_ = context.Operators.Distinct<Condition>(d_);
        return e_;
    }


    [CqlExpressionDefinition("Latest injury due to falling rock")]
    public Condition Latest_injury_due_to_falling_rock(CqlContext context) =>
        context.GetOrCompute(_cacheIndex_Latest_injury_due_to_falling_rock, Latest_injury_due_to_falling_rock_Compute);

    private const long _cacheIndex_Latest_injury_due_to_falling_rock = -4330520114394964250L;

    private Condition Latest_injury_due_to_falling_rock_Compute(CqlContext context)
    {
        IEnumerable<Condition> a_ = this.Injury_due_to_falling_rock_within_measurement_period(context);
        IEnumerable<Condition> b_ = context.Operators.Distinct<Condition>(a_);

        object c_(Condition @this) {
            DataType f_ = @this?.Onset;
            object j_ = f_ switch
            {
                Age g_ => g_.ValueElement,
                FhirDateTime h_ => context.Operators.Convert<CqlDateTime>(h_),
                FhirString i_ => i_.Value,
                _ => null,
            };
            return j_ as CqlDateTime;
        }

        IEnumerable<Condition> d_ = context.Operators.SortBy<Condition>(b_, c_, System.ComponentModel.ListSortDirection.Ascending);
        Condition e_ = context.Operators.Last<Condition>(d_);
        return e_;
    }


    [CqlExpressionDefinition("Tiny Umbrella Supply within 7 days after most recent injury due to falling rock")]
    [CqlTag("description", "\"recording of the (latest) rock fall condition within the measurement period\"")]
    [CqlTag("fhirquery", "akin to /SupplyDelivery?supplied-item=http://acme.org/product-catalog|U707&ocurrence-datetime=lt[Condition onset date+7 days]")]
    [CqlTag("datarequirement", "\"suppliedItem.item.ofType(CodeableConcept)\",\"occurrenceDateTime\",\"patient\"]")]
    [CqlTag("coderequirement", "SupplyDelivery.item.orfType(CodeableConcept) http://acme.org/product-catalog|U707")]
    public IEnumerable<SupplyDelivery> Tiny_Umbrella_Supply_within_7_days_after_most_recent_injury_due_to_falling_rock(CqlContext context) =>
        context.GetOrCompute(_cacheIndex_Tiny_Umbrella_Supply_within_7_days_after_most_recent_injury_due_to_falling_rock, Tiny_Umbrella_Supply_within_7_days_after_most_recent_injury_due_to_falling_rock_Compute);

    private const long _cacheIndex_Tiny_Umbrella_Supply_within_7_days_after_most_recent_injury_due_to_falling_rock = 8767411941886803436L;

    private IEnumerable<SupplyDelivery> Tiny_Umbrella_Supply_within_7_days_after_most_recent_injury_due_to_falling_rock_Compute(CqlContext context)
    {
        IEnumerable<SupplyDelivery> a_ = context.Operators.Retrieve<SupplyDelivery>(new RetrieveParameters(default, default, default, "http://hl7.org/fhir/StructureDefinition/SupplyDelivery"));

        bool? b_(SupplyDelivery SD) {
            SupplyDelivery.SuppliedItemComponent e_ = SD?.SuppliedItem;
            DataType f_ = e_?.Item;
            CqlConcept g_ = FHIRHelpers_4_0_1.Instance.ToConcept(context, f_ as CodeableConcept);
            CqlCode h_ = this.Tiny_Umbrella(context);
            CqlConcept i_ = context.Operators.ConvertCodeToConcept(h_);
            bool? j_ = context.Operators.Equivalent(g_, i_);
            Condition k_ = this.Latest_injury_due_to_falling_rock(context);
            Condition[] l_ = [
                k_,
            ];

            bool? m_(Condition C) {
                DataType r_ = C?.Onset;
                object v_ = r_ switch
                {
                    FhirDateTime s_ => context.Operators.Convert<CqlDateTime>(s_),
                    Age t_ => t_.ValueElement,
                    FhirString u_ => u_.Value,
                    _ => null,
                };
                DataType w_ = SD?.Occurrence;
                CqlDateTime y_ = w_ is FhirDateTime x_ ? context.Operators.Convert<CqlDateTime>(x_) : null;
                CqlQuantity z_ = context.Operators.Quantity(7m, "days");
                CqlDateTime aa_ = context.Operators.Subtract(y_, z_);
                CqlInterval<CqlDateTime> ab_ = context.Operators.Interval(aa_, y_, true, false);
                bool? ac_ = context.Operators.In<CqlDateTime>(v_ as CqlDateTime, ab_, (string)default);
                bool? ad_ = context.Operators.Not((bool?)(y_ is null));
                bool? ae_ = context.Operators.And(ac_, ad_);
                return ae_;
            }

            IEnumerable<Condition> n_ = context.Operators.Where<Condition>((IEnumerable<Condition>)l_, m_);
            Condition o_ = context.Operators.SingletonFrom<Condition>(n_);
            bool? p_ = context.Operators.Not((bool?)(o_ is null));
            bool? q_ = context.Operators.And(j_, p_);
            return q_;
        }

        IEnumerable<SupplyDelivery> c_ = context.Operators.Where<SupplyDelivery>(a_, b_);
        IEnumerable<SupplyDelivery> d_ = context.Operators.Distinct<SupplyDelivery>(c_);
        return d_;
    }


    #endregion Functions and Expressions

    #region Singleton Lifetime Members

    private RR23_1_0_0() {}

    public static RR23_1_0_0 Instance { get; } = new();

    #endregion

    #region ILibrary Implementation

    public string Name => "RR23";
    public string Version => "1.0.0";
    public ILibrary[] Dependencies => [FHIRHelpers_4_0_1.Instance];

    #endregion ILibrary Implementation

}
