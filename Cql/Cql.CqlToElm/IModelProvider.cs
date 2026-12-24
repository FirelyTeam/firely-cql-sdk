/*
 * Copyright (c) 2025, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Hl7.Cql.Model;

namespace Hl7.Cql.CqlToElm
{
    /// <summary>
    /// Defines methods for managing the models available during conversion.
    /// </summary>
    public interface IModelProvider
    {
        /// <summary>
        /// Adds the model to this provider.
        /// </summary>
        /// <param name="model">The model to add.</param>
        /// <returns><see langword="this"/></returns>
        /// <exception cref="System.ArgumentException">When a model with the same URI and a conflicting version specifier is already provided</exception>
        IModelProvider Add(ModelInfo model);

        /// <summary>
        /// Gets the model with URI <paramref name="uri"/>, and optionally with the specified
        /// <paramref name="version"/>
        /// </summary>
        /// <param name="uri">The uri of the model</param>
        /// <param name="version">An optional version.</param>
        /// <param name="model">The model, if found.</param>
        /// <returns>True if the model was found.</returns>
        /// <exception cref="ArgumentException">If two models with the same name and different versions are available,
        /// and <paramref name="version"/> is <see langword="null" /> or white space.</exception>
        bool TryGetModelFromUri(string uri, [NotNullWhen(true)] out ModelInfo? model, string? version = null);

        /// <summary>
        /// Gets the model with name <paramref name="name"/>, and optionally with the specified
        /// <paramref name="version"/>
        /// </summary>
        /// <param name="name">The name of the model</param>
        /// <param name="version">An optional version.</param>
        /// <param name="model">The model, if found.</param>
        /// <returns>True if the model was found.</returns>
        /// <exception cref="ArgumentException">If two models with the same name and different versions are available,
        /// and <paramref name="version"/> is <see langword="null" /> or white space.</exception>
        bool TryGetModelFromName(string name, [NotNullWhen(true)] out ModelInfo? model, string? version = null);

        /// <summary>
        /// Gets the conversion info from one qualified type name to another, declared for the type itself or else for its
        /// nearest base type that has one.
        /// </summary>
        /// <param name="fromQualifiedTypeName">The type to convert from</param>
        /// <param name="toQualifiedTypeName">The type to convert to</param>
        /// <param name="conversionFunctionName">The resulting function</param>
        /// <returns>True if a function is defined; otherwise, false.</returns>
        bool TryGetConversionFunctionName(string fromQualifiedTypeName, string toQualifiedTypeName, [NotNullWhen(true)] out string? conversionFunctionName);

        /// <summary>
        /// Gets all conversions from <paramref name="fromQualifiedTypeName"/>, declared for the type itself or for its base
        /// types: one for each type it converts to, that of the nearest base type.
        /// </summary>
        /// <param name="fromQualifiedTypeName">The type to convert from</param>
        /// <param name="conversions">Tuples containing target types and their corresponding conversion functions.</param>
        /// <returns>True if at least one function is defined; otherwise, false.</returns>
        bool TryGetConversionFunctions(string fromQualifiedTypeName, [NotNullWhen(true)] out (string To, string Function)[]? conversions);

        /// <summary>
        /// The conversions that the models declare for <paramref name="fromQualifiedTypeName"/> itself, then those they
        /// declare for its base type, and so on up to the root, whichever model each of these types is in. Several of
        /// them can convert to the same type: the first is the one to use, so a type's own conversion wins over an
        /// inherited one, and a nearer base type's over that of a more distant one.
        /// </summary>
        /// <remarks>
        /// A provider that does not implement this cannot tell which type declares a conversion, so all its conversions
        /// are taken to be declared by <paramref name="fromQualifiedTypeName"/> itself.
        /// </remarks>
        /// <param name="fromQualifiedTypeName">The type to convert from</param>
        internal IEnumerable<ModelConversion> FindConversions(string fromQualifiedTypeName) =>
            TryGetConversionFunctions(fromQualifiedTypeName, out var conversions)
                ? conversions.Select(conversion => new ModelConversion(fromQualifiedTypeName, conversion.To, conversion.Function, ModelNameOf(fromQualifiedTypeName)!))
                : [];

        /// <summary>
        /// The name of the model that declares the class <paramref name="qualifiedTypeName"/>, or <see langword="null"/>
        /// when no model does.
        /// </summary>
        /// <remarks>
        /// A provider that does not implement this cannot tell where the name of the model ends, so it is taken to end
        /// at the first dot.
        /// </remarks>
        /// <param name="qualifiedTypeName">The name of the class, qualified with the name of its model.</param>
        internal string? ModelNameOf(string qualifiedTypeName) => qualifiedTypeName.Split('.', 2)[0];

        /// <summary>
        /// Ges all types known across all models.
        /// </summary>
        IEnumerable<TypeInfo> AllTypes { get; }
    }

    /// <summary>
    /// An implicit conversion a model declares.
    /// </summary>
    /// <param name="From">The type that declares the conversion, qualified with the name of its model.</param>
    /// <param name="To">The type it converts to, qualified with the name of its model.</param>
    /// <param name="Function">The function that converts, qualified with the name of its library.</param>
    /// <param name="Model">The name of the model that declares the conversion.</param>
    internal sealed record ModelConversion(string From, string To, string Function, string Model);
}
