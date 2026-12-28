/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Hl7.Cql.Abstractions.Infrastructure;
using Hl7.Cql.Elm;
using Hl7.Cql.Primitives;
using Element = Hl7.Cql.Elm.Element;

namespace Hl7.Cql.Compiler;

/// <summary>
/// Resolving the .NET type for an ELM element or type specifier.
/// </summary>
partial class CodeBuilderContext
{
    private Type? TypeFor(
        Element element,
        bool throwIfNotFound = true)
    {
        if (element?.resultTypeSpecifier != null)
            return TypeFor(element.resultTypeSpecifier, throwIfNotFound);

        if (!string.IsNullOrWhiteSpace(element?.resultTypeName?.Name))
            return _typeResolver.ResolveType(element!.resultTypeName!.Name, throwIfNotFound);

        switch (element)
        {
            case ExpressionRef expressionRef:
            {
                var libraryName = expressionRef.libraryName ?? _libraryContext.LibraryVersionedIdentifier;
                if (!_libraryContext.LibraryDefinitions.TryGetDefinition(libraryName, expressionRef.name, out var definition))
                {
                    if (throwIfNotFound)
                        throw new InvalidOperationException($"Unabled to get an expression by name : '{libraryName}.{expressionRef.name}'");
                    return null;
                }

                var returnType = definition.ReturnType;
                return returnType;
            }

            case ExpressionDef { expression: not null } def:
            {
                using (PushElement(def.expression))
                {
                    var type = TypeFor(def.expression, throwIfNotFound: false);
                    if (type == null)
                    {
                        if (def.expression is SingletonFrom singleton)
                        {
                            type = TypeFor(singleton, throwIfNotFound: false);
                            if (type == null)
                            {
                                if (singleton.operand is Retrieve retrieve && retrieve.dataType != null)
                                {
                                    type = _typeResolver.ResolveType(retrieve.dataType.Name, throwIfNotFound);
                                    if (type != null)
                                        return type;
                                }
                            }
                            else return type;
                        }
                    }
                }
                break;
            }

            case Property propertyExpression when !string.IsNullOrWhiteSpace(propertyExpression.path):
            {
                // The same resolution that emits the access (see CodeBuilderContext.PropertyPaths.cs):
                // the path is walked segment by segment against the static type of the source and,
                // where that type erases a choice, against the alternatives of the choice.
                if (PropertyStaticValue(propertyExpression, throwIfNotFound) is { } value)
                    return CqlTypeOf(value.Type);
                break;
            }

            case Elm.AliasRef or Elm.OperandRef or Elm.QueryLetRef when ResolveReference((Elm.Expression)element) is { } reference:
                return reference.Value.Type;
        }

        if (throwIfNotFound)
            throw this.NewExpressionBuildingException("Cannot resolve type for expression");

        return null;
    }

    private Type? TypeFor(
        TypeSpecifier? resultTypeSpecifier,
        bool throwIfNotFound = true)
    {
        if (resultTypeSpecifier == null)
            return typeof(object);

        if (resultTypeSpecifier is IntervalTypeSpecifier interval)
        {
            var pointType = TypeFor(interval.pointType!, false);
            if (pointType == null)
            {
                if (throwIfNotFound)
                    throw new ArgumentException($"Cannot resolve type for typeSpecifier {interval.pointType}");

                return null;
            }

            var intervalType = typeof(CqlInterval<>).MakeGenericType(pointType);
            return intervalType;
        }

        if (resultTypeSpecifier is NamedTypeSpecifier named)
        {
            var type = ProfileModelTypeFor(named.name.Name!) ?? _typeResolver.ResolveType(named.name.Name!, false);
            if (type == null && throwIfNotFound)
                throw new ArgumentException($"Cannot resolve type for typeSpecifier {named.name.Name}");
            return type!;
        }

        if (resultTypeSpecifier is ChoiceTypeSpecifier choice)
        {
            // ELM produced by some translators contains choice types whose alternatives are all
            // the same type (e.g. Choice<Condition, Condition>). In that case, use the single
            // distinct type so the generated code stays strongly typed instead of falling back
            // to object (and a dispatch over the alternatives for every property access).
            if (choice.choice is { Length: > 0 } choices)
            {
                Type? singleType = null;
                foreach (var choiceTypeSpecifier in choices)
                {
                    var choiceType = TypeFor(choiceTypeSpecifier, throwIfNotFound: false);
                    if (choiceType == null || (singleType != null && choiceType != singleType))
                        return typeof(object);

                    singleType = choiceType;
                }

                return singleType!;
            }

            return typeof(object);
        }

        if (resultTypeSpecifier is ListTypeSpecifier list)
        {
            if (list.elementType == null)
            {
                if (throwIfNotFound)
                    throw new ArgumentException("ListTypeSpecifier must have a non-null elementType");

                return null;
            }

            var elementType = TypeFor(list.elementType, throwIfNotFound);
            if (elementType == null)
            {
                if (throwIfNotFound)
                    throw new ArgumentException($"Cannot resolve type for typeSpecifier {list.elementType}");

                return null;
            }

            var enumerableOfElementType = typeof(IEnumerable<>).MakeGenericType(elementType);
            return enumerableOfElementType;
        }

        if (resultTypeSpecifier is TupleTypeSpecifier tuple)
        {
            // witnessed in ELM:
            //"type" : "TupleTypeSpecifier",
            //"resultTypeSpecifier" : {
            //      "type" : "TupleTypeSpecifier",
            //      "element": { ... x ... }
            // },
            // "element": { ... y ... }
            //
            // In the example above, x and y have different structures.
            // Code handles x but not y
            if (resultTypeSpecifier.resultTypeSpecifier != null)
                return TypeFor(tuple.resultTypeSpecifier, throwIfNotFound);

            return TupleTypeFor(tuple);
        }

        if (throwIfNotFound)
            throw new NotImplementedException().WithContext(this);

        return null;
    }

    private Type TupleTypeFor(TupleTypeSpecifier tuple, Func<Type, Type>? changeType = null)
    {
        var elements = tuple.element;

        if (elements?.Length == 0)
            return typeof(object);

        var elementTuples = elements!.SelectToArray(e => (e.name, e.elementType));
        return TupleTypeFor(elementTuples, changeType);
    }

    private Type TupleTypeFor(Elm.Tuple tuple, Func<Type, Type>? changeType = null)
    {
        var elements = tuple.element;

        if (elements?.Length == 0)
            return typeof(object);

        var elementTuples = elements!
            .SelectToArray(e => (e.name, e.value.resultTypeSpecifier
                                         ?? throw new InvalidOperationException($"Tuple element value does not have a resultTypeSpecifier").WithContext(this)));
        return TupleTypeFor(elementTuples, changeType);
    }

    private Type TupleTypeFor((string name, TypeSpecifier elementType)[] elements, Func<Type, Type>? changeType)
    {
        var tupleFields = elements!
            .Select(el =>
            {
                if (el.elementType == null)
                    throw this.NewExpressionBuildingException(
                        $"Tuple element {el.name} has a null {nameof(el.elementType)} property.  This property is required.");

                var type = TypeFor(el.elementType)!;
                if (changeType != null)
                    type = changeType(type);

                return (type, el.name);
            })
            .ToList();

        return _tupleBuilderCache.CreateOrGetTupleTypeFor(tupleFields);
    }

    /// <summary>
    /// The type of <paramref name="typeName"/> where a profile model (QICore, USCore) declares the name
    /// with another meaning than the FHIR model, whose URL it shares; otherwise <see langword="null"/>.
    /// Both declare <c>Status</c>: the FHIR model as the code of <c>VerificationResult.status</c>, the
    /// profile models as a String, the type of the <c>status</c> of their vital signs profiles. In a
    /// library that uses a profile model, the name is the profile model's.
    /// </summary>
    private Type? ProfileModelTypeFor(string typeName) =>
        typeName == "{http://hl7.org/fhir}Status" && UsesProfileModel
            ? typeof(string)
            : null;

    /// <summary>
    /// Whether the library uses a model that shares the FHIR model's URL under another name.
    /// </summary>
    private bool UsesProfileModel =>
        _libraryContext.Library.usings?.Any(@using => @using is { uri: "http://hl7.org/fhir", localIdentifier: not "FHIR" }) == true;
}
