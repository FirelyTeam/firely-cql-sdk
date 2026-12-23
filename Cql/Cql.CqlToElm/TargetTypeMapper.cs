/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using System.Collections.Concurrent;
using Hl7.Cql.Elm;
using Hl7.Cql.Model;

namespace Hl7.Cql.CqlToElm
{
    /// <summary>
    /// Writes the types of a model that maps onto another model, such as QICore onto FHIR, as the types they map to.
    /// </summary>
    /// <remarks>
    /// The translator type-checks against the types of the model a library uses, and writes each type in the ELM as the
    /// type it maps to: in the namespace of the model's <c>targetUrl</c>, named after the type's <c>target</c> where it
    /// has one and after the type itself otherwise. A choice is mapped member by member, so a choice of two profiles of
    /// the same base type becomes a choice of that type twice. Types of a model without a <c>targetUrl</c> are written as
    /// they are.
    /// </remarks>
    internal sealed class TargetTypeMapper(IModelProvider modelProvider)
    {
        private static readonly Assembly ElmAssembly = typeof(Element).Assembly;

        // The settable properties of each ELM type, in declaration order, as the copy reads and writes them.
        private static readonly ConcurrentDictionary<Type, PropertyInfo[]> PropertiesByType = new();

        // A library names the same few types many times over, and finding a type scans its model.
        private readonly Dictionary<XmlQualifiedName, XmlQualifiedName> mappedNames = [];

        /// <summary>
        /// Whether any of <paramref name="usings"/> names a model that maps onto another model, so that the types a
        /// library declares itself can be mapped.
        /// </summary>
        public bool MapsAny(IEnumerable<UsingDef> usings) =>
            usings.Any(u => u.uri is { } uri
                            && modelProvider.TryGetModelFromUri(uri, out var model)
                            && !string.IsNullOrEmpty(model.targetUrl));

        /// <summary>
        /// Whether any of <paramref name="usings"/>, read from ELM, was written for a model that maps onto another model.
        /// Such a <c>using</c> has the uri of the model it maps to and keeps only its own local name, which is then not the
        /// name of the model with that uri. The local name is all there is to tell by, so a model that maps onto none looks
        /// mapped when it is used under another name (<c>called</c>), and a mapped one does not when it is given the name of
        /// the model it maps to.
        /// </summary>
        public bool AnyWasMapped(IEnumerable<UsingDef> usings) =>
            usings.Any(u => u.uri is { } uri
                            && modelProvider.TryGetModelFromUri(uri, out var model)
                            && u.localIdentifier != model.name);

        /// <summary>
        /// Whether <paramref name="model"/> maps onto the model named <paramref name="targetName"/>.
        /// </summary>
        public bool MapsOnto(ModelInfo model, string targetName) =>
            !string.IsNullOrEmpty(model.targetUrl)
            && modelProvider.TryGetModelFromUri(model.targetUrl, out var target)
            && target.name == targetName;

        /// <summary>
        /// The type <paramref name="qualifiedName"/> maps to, or <paramref name="qualifiedName"/> itself when its model
        /// maps onto no other model.
        /// </summary>
        private XmlQualifiedName Map(XmlQualifiedName qualifiedName)
        {
            if (!mappedNames.TryGetValue(qualifiedName, out var mapped))
                mappedNames[qualifiedName] = mapped = MapUncached(qualifiedName);
            return mapped;
        }

        private XmlQualifiedName MapUncached(XmlQualifiedName qualifiedName)
        {
            if (!qualifiedName.Name.StartsWith('{'))
                return qualifiedName;

            var (uri, name) = qualifiedName;
            var found = modelProvider.TryFindTypeInfoByName(uri, name, out var typeInfo, out var model);
            if (model is null || string.IsNullOrEmpty(model.targetUrl))
                return qualifiedName;

            var target = found
                ? typeInfo switch
                {
                    ClassInfo classInfo => classInfo.target,
                    SimpleTypeInfo simpleTypeInfo => simpleTypeInfo.target,
                    _ => null,
                }
                : null;
            return QualifiedName.MakeQualifiedTypeName(model.targetUrl, string.IsNullOrEmpty(target) ? name : target);
        }

        /// <summary>
        /// Writes a <c>using</c> of a model that maps onto another model as a <c>using</c> of the model it maps to: its
        /// <c>targetUrl</c>, and its <c>targetVersion</c>, which is absent where the model gives none.
        /// </summary>
        private void MapUsing(UsingDef usingDef)
        {
            if (usingDef.uri is { } uri
                && modelProvider.TryGetModelFromUri(uri, out var model)
                && !string.IsNullOrEmpty(model.targetUrl))
            {
                usingDef.uri = model.targetUrl;
                usingDef.version = string.IsNullOrEmpty(model.targetVersion) ? null : model.targetVersion;
            }
        }

        /// <summary>
        /// A copy of <paramref name="element"/> in which every type is the type it maps to.
        /// </summary>
        /// <remarks>
        /// The translator shares the elements of a definition with the references to it, also from other libraries, and
        /// those keep type-checking against the unmapped types. The copy therefore leaves <paramref name="element"/> as it
        /// is. An element the translator derived from an ELM type is copied as that ELM type, so the copy holds ELM only.
        /// Errors are not copied: a library shares the errors it reaches through an include with that include.
        /// </remarks>
        public T MapCopy<T>(T element) where T : class => (T)Copy(element, new Dictionary<object, object>(ReferenceEqualityComparer.Instance))!;

        private object? Copy(object? value, Dictionary<object, object> copies)
        {
            switch (value)
            {
                case null:
                    return null;
                case XmlQualifiedName qualifiedName:
                    return Map(qualifiedName);
                case string or ValueType:
                    return value;
                // An error is the same object in every library that reaches it, and names no type.
                case CqlToElmError:
                    return value;
                case Array array:
                    var elementType = array.GetType().GetElementType()!;
                    if (!IsElmType(elementType))
                        return array;
                    var arrayCopy = Array.CreateInstance(elementType, array.Length);
                    for (var i = 0; i < array.Length; i++)
                        arrayCopy.SetValue(Copy(array.GetValue(i), copies), i);
                    return arrayCopy;
            }

            if (!IsElmType(value.GetType()))
                return value;

            // An element can be reached more than once, such as a type shared by several nodes, and is copied once.
            if (copies.TryGetValue(value, out var existing))
                return existing;

            var elmType = value.GetType();
            while (elmType.Assembly != ElmAssembly)
                elmType = elmType.BaseType!;

            var copy = Activator.CreateInstance(elmType)!;
            copies[value] = copy;
            foreach (var property in PropertiesByType.GetOrAdd(elmType, SettableProperties))
                property.SetValue(copy, Copy(property.GetValue(value), copies));

            if (copy is UsingDef usingDef)
                MapUsing(usingDef);
            return copy;
        }

        private static bool IsElmType(Type type) =>
            !type.IsEnum && (type.IsAssignableTo(typeof(Element)) || type.Assembly == ElmAssembly);

        private static PropertyInfo[] SettableProperties(Type type) =>
            type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
                .Where(p => p.CanRead && p.GetSetMethod() is not null && p.GetIndexParameters().Length == 0)
                .ToArray();
    }
}
