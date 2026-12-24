/*
 * Copyright (c) 2025, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Hl7.Cql.Elm;

namespace Hl7.Cql.CqlToElm
{
    /// <summary>
    /// Provides localized error messages.
    /// </summary>
    internal class MessageProvider
    {
        internal MessageProvider(CultureInfo culture)
        {
            Culture = culture;
        }

        public CultureInfo Culture { get; }

        /// <summary>
        /// Renders a type for a message. Some expressions rejected during validation carry no result
        /// type, and the message describing a later failure on such an expression is built from it,
        /// so a missing type renders the way <see cref="FunctionDef.ToString"/> renders one.
        /// </summary>
        private static string TypeName(TypeSpecifier? type) => type?.ToString() ?? "(missing)";

        /// <summary>
        /// Renders the types of the arguments of a call, as a message writes them between the parentheses of Name(types).
        /// </summary>
        private static string ArgumentTypes(IEnumerable<Expression> arguments) => string.Join(", ", arguments.Select(a => TypeName(a.resultTypeSpecifier)));

        /// <summary>
        /// Renders a function with its operand types, which tell it from its overloads: Name(types).
        /// </summary>
        public static string WithOperandTypes(string name, IEnumerable<TypeSpecifier?> operandTypes) => $"{name}({string.Join(", ", operandTypes.Select(TypeName))})";

        public string AmbiguousType(string name, params string[] modelNames)
            => string.Format(Culture, Messages.AmbiguousTypeName, name, string.Join(", ", modelNames));

        public string CallIsAmbiguous(string name, Expression[] arguments, SignatureMatchResult[] others) {
            var argTypeString = ArgumentTypes(arguments);
            // The call, then one line per overload it is ambiguous with, each written as the call is: Name(types). The lines
            // are sorted, so that the message does not depend on the order in which a library defines the overloads.
            var errorSb = new StringBuilder();
            errorSb.AppendLine(string.Format(Culture, Messages.CallIsAmbiguous, name, argTypeString));
            foreach (var matchTypeString in others.Select(match => ArgumentTypes(match.Arguments.Select(od => od.Result))).Order(StringComparer.Ordinal))
            {
                errorSb.AppendLine(CultureInfo.InvariantCulture, $"\t- {name}({matchTypeString})");
            }
            return errorSb.ToString();
        }

        public string CannotResolveCircularReference(string name) =>
             string.Format(Culture, Messages.CannotResolveCircularReference, name);
        /// <summary>
        /// The error of a reference to one overload of a function, which its operand types tell from the others.
        /// </summary>
        public string CannotResolveCircularReference(string name, IEnumerable<TypeSpecifier?> operandTypes) =>
            CannotResolveCircularReference(WithOperandTypes(name, operandTypes));
        public string ConstructNotImplemented(string ruleName, string sourceText) =>
            string.Format(Culture, Messages.ConstructNotImplemented, ruleName, sourceText);
        public string ConversionLibraryNotIncluded(TypeSpecifier? from, TypeSpecifier? to, string library, string function) =>
            string.Format(Culture, Messages.ConversionLibraryNotIncluded, TypeName(from), TypeName(to), library, function);
        public string CouldNotDetermineBirthDateElement(TypeSpecifier? patientType) =>
            string.Format(Culture, Messages.CouldNotDetermineBirthDateElement, TypeName(patientType));
        public string CouldNotResolveContextName(string contextName, params string[] modelNames) =>
            string.Format(Culture, Messages.CouldNotResolveContextName, contextName, string.Join(", ", modelNames));
        /// <summary>
        /// The error of a call that does not resolve. The precision of a timing phrase, which the author wrote as a
        /// keyword rather than as an argument, is not listed among the argument types but named after the call, as
        /// written in the phrase: without it the call might read as one that resolves.
        /// </summary>
        public string CouldNotResolveFunction(string functionName, params Expression[] arguments) =>
            arguments.FirstOrDefault(ElmFactory.IsPhrasePrecision) is Literal { value: { } precision }
                ? string.Format(Culture, Messages.CouldNotResolveFunctionWithPrecision, functionName,
                    ArgumentTypes(arguments.Where(argument => !ElmFactory.IsPhrasePrecision(argument))), precision.ToLowerInvariant())
                : string.Format(Culture, Messages.CouldNotResolveFunction, functionName, ArgumentTypes(arguments));
        public string CouldNotResolveFunction(string functionName, params TypeSpecifier?[] types) =>
            string.Format(Culture, Messages.CouldNotResolveFunction, functionName, string.Join(", ", types.Select(TypeName)));
        public string CouldNotResolveInLibrary(string identifier, string library) =>
            string.Format(Culture, Messages.CouldNotResolveInLibrary, identifier, library);
        public string CouldNotResolveInCurrent(string identifier) =>
            string.Format(Culture, Messages.CouldNotResolveInCurrent, identifier);
        public string CouldNotResolveModel(string name) =>
             string.Format(Culture, Messages.CouldNotResolveModel, name);
        public string ExceptRemovesNothing(string writtenName, TypeSpecifier leftElementType, TypeSpecifier rightElementType) =>
            string.Format(Culture, Messages.ExceptRemovesNothing, writtenName, leftElementType, rightElementType);
        public string ExpressionCannotBeLibraryRef(string library) =>
            string.Format(Culture, Messages.ExpressionCannotBeLibraryRef, library);
        public string FoundMultipleLibraries(string name) =>
            string.Format(Culture, Messages.FoundMultipleLibraries, name);        
        public string DataTypeNotRetrievable(object type) =>
            string.Format(Culture, Messages.DataTypeNotRetrievable, type);
        public string FluentFunctionCalledWithoutFluentSyntax(string functionName, params Expression[] arguments) =>
            string.Format(Culture, Messages.FluentFunctionCalledWithoutFluentSyntax, functionName, ArgumentTypes(arguments));
        /// <summary>
        /// The error of a call in method syntax that only a function that is not fluent takes. It names that function: a
        /// System operator, or a function of <paramref name="library"/>, or of the calling library when that is null.
        /// </summary>
        /// <param name="functionName">The name of the function.</param>
        /// <param name="arguments">The arguments of the call, the target first.</param>
        /// <param name="isSystemOperator">Whether the function is a System operator.</param>
        /// <param name="library">The name of the included library that defines the function, if any.</param>
        /// <param name="operandTypes">The types of the operands of the function that the call has arguments for, or null when several of its overloads take the call.</param>
        public string FunctionCalledFluentlyIsNotFluent(string functionName, Expression[] arguments, bool isSystemOperator,
            string? library, IEnumerable<TypeSpecifier?>? operandTypes)
        {
            var function = operandTypes is null ? functionName : WithOperandTypes(functionName, operandTypes);
            return string.Format(Culture, Messages.FunctionCalledFluentlyIsNotFluent, functionName, ArgumentTypes(arguments),
                isSystemOperator ? $"the System operator {function}"
                : library is null ? $"the function {function} of this library"
                : $"the function {function} of library {library}");
        }
        public string FluentFunctionHidesSystemOperator(string name, IEnumerable<TypeSpecifier?> operandTypes, IEnumerable<TypeSpecifier?> systemOperandTypes) =>
            string.Format(Culture, Messages.FluentFunctionHidesSystemOperator, name, string.Join(", ", operandTypes.Select(TypeName)),
                string.Join(", ", systemOperandTypes.Select(TypeName)));
        public string FunctionDiffersOnlyByProfile(string name, IEnumerable<object?> declaredOperandTypes, IEnumerable<object?> elmOperandTypes) =>
            string.Format(Culture, Messages.FunctionDiffersOnlyByProfile, name, string.Join(", ", declaredOperandTypes), string.Join(", ", elmOperandTypes));
        public string FunctionHidesSystemOperator(string name, IEnumerable<TypeSpecifier?> operandTypes, IEnumerable<TypeSpecifier?> systemOperandTypes) =>
            string.Format(Culture, Messages.FunctionHidesSystemFunction, name, string.Join(", ", operandTypes.Select(TypeName)),
                $"the System operator {name}({string.Join(", ", systemOperandTypes.Select(TypeName))})", "the System operator");
        public string FunctionHidesFhirPathMethod(string name, IEnumerable<TypeSpecifier?> operandTypes) =>
            string.Format(Culture, Messages.FunctionHidesSystemFunction, name, string.Join(", ", operandTypes.Select(TypeName)),
                $"the FHIRPath method {name}", "the FHIRPath method");
        public string FunctionRedefined(string name) =>
            string.Format(Culture, Messages.FunctionRedefined, name);
        public string IdentifierAlreadyInUse(string name) =>
            string.Format(Culture, Messages.IdentifierAlreadyInUse, name);
        public string IdentifierAlreadyInScope(string name) =>
            string.Format(Culture, Messages.IdentifierAlreadyInScope, name);
        public string IdentifierIsPrivate(string identifier, string library) =>
            string.Format(Culture, Messages.IdentifierIsPrivate, identifier, library);
        public string IntersectIsAlwaysEmpty(string writtenName, TypeSpecifier leftElementType, TypeSpecifier rightElementType) =>
            string.Format(Culture, Messages.IntersectIsAlwaysEmpty, writtenName, leftElementType, rightElementType);
        /// <summary>
        /// The error on an interval on the left of <c>in</c> with an interval on the right: the call does not resolve,
        /// and <paramref name="includedIn"/>, the <c>included in</c> phrase with the precision written, is suggested.
        /// </summary>
        public string IntervalInIntervalSuggestsIncludedIn(string includedIn, params Expression[] arguments) =>
            string.Format(Culture, Messages.IntervalInIntervalSuggestsIncludedIn, CouldNotResolveFunction("In", arguments), includedIn);
        /// <summary>
        /// The error on an interval on the left of <c>contains</c> with an interval on the right: the call does not
        /// resolve, and <paramref name="includes"/>, the <c>includes</c> phrase with the precision written, is suggested.
        /// </summary>
        public string IntervalContainsIntervalSuggestsIncludes(string includes, params Expression[] arguments) =>
            string.Format(Culture, Messages.IntervalContainsIntervalSuggestsIncludes, CouldNotResolveFunction("Contains", arguments), includes);
        public string ModelResolvedThroughUsedModel(string modelName, string typeName, string usedModel, string modelUrl) =>
            string.Format(Culture, Messages.ModelResolvedThroughUsedModel, modelName, typeName, usedModel, modelUrl);
        public string NamedTypeRequiredInContext() => Messages.NamedTypeRequiredInContext;
        public string SyntaxError(string parserMessage) =>
            string.Format(Culture, Messages.SyntaxError, parserMessage);
        public string TypeCannotBeCast(TypeSpecifier from, TypeSpecifier to) =>
            string.Format(Culture, Messages.TypeCannotBeCast, from, to);
        public string TypeFoundIsNotExpected(TypeSpecifier found, TypeSpecifier expected) =>
            string.Format(Culture, Messages.TypeFoundIsNotExpected, expected, found);
        public string TypeNameDeclaredByMultipleModels(string typeName, IEnumerable<string> declaredBy, string taken) =>
            string.Format(Culture, Messages.TypeNameDeclaredByMultipleModels, typeName, string.Join(", ", declaredBy), taken);
        public string UnexpectedLibraryReference() =>
            Messages.UnexpectedLibraryReference;
        public string UnexpectedTypeReference() =>
            Messages.UnexpectedTypeReference;
        public string UnableToResolveLibrary(string library, string? version = null) =>
          string.Format(Culture, Messages.UnableToResolveLibrary, library, version ?? "latest");
        public string UnableToResolveLibraryOnIncludeCycle(string library, IEnumerable<string> librariesOnCycle) =>
          string.Format(Culture, Messages.UnableToResolveLibraryOnIncludeCycle, library, string.Join(", which includes ", librariesOnCycle));
        public string UnableToResolveReferenceLibrary(string library, string? version, IEnumerable<string> conflictingNames) =>
          string.Format(Culture, Messages.UnableToResolveReferenceLibrary, library, version ?? "latest", string.Join(", ", conflictingNames.Distinct().Select(name => $"'{name}'")));


    }
}
