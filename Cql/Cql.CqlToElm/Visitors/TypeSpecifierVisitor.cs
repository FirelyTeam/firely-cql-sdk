/*
 * Copyright (c) 2025, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Hl7.Cql.CqlToElm.Grammar;
using Hl7.Cql.Elm;

namespace Hl7.Cql.CqlToElm.Visitors
{
    internal sealed class TypeSpecifierVisitor(
        // Owning LibraryBuilder
        LibraryBuilder libraryBuilder,
        // Services
        IOptions<CqlToElmOptions> cqlToElmOptions,
        IModelProvider modelProvider,
        MessageProvider messageProvider)
        : Visitor<TypeSpecifier>
    {
        private MessageProvider MessageProvider => messageProvider;
        private LibraryBuilder LibraryBuilder => libraryBuilder;
        private CqlToElmOptions CqlToElmOptions { get; } = cqlToElmOptions.Value;

        //     : 'Choice' '<' typeSpecifier (',' typeSpecifier)* '>'
        public override TypeSpecifier VisitChoiceTypeSpecifier([NotNull] cqlParser.ChoiceTypeSpecifierContext context)
        {
            var choice = new ChoiceTypeSpecifier
            {
                choice = context.typeSpecifier().Select(Visit).ToArray(),
            }.WithLocator(context.Locator());

            return choice;
        }

        //    : 'Interval' '<' typeSpecifier '>'
        public override TypeSpecifier VisitIntervalTypeSpecifier([NotNull] cqlParser.IntervalTypeSpecifierContext context)
        {
            var pointType = Visit(context.typeSpecifier());
            var its = new IntervalTypeSpecifier
            {
                pointType = pointType,
            }.WithLocator(context.Locator());

            return its;
        }

        //    : 'List' '<' typeSpecifier '>'
        public override TypeSpecifier VisitListTypeSpecifier([NotNull] cqlParser.ListTypeSpecifierContext context)
        {
            var elementType = Visit(context.typeSpecifier());
            var lts = new ListTypeSpecifier
            {
                elementType = elementType,
            }.WithLocator(context.Locator());

            return lts;
        }

        // : 'Tuple' '{' tupleElementDefinition (',' tupleElementDefinition)* '}'
        public override TypeSpecifier VisitTupleTypeSpecifier([NotNull] cqlParser.TupleTypeSpecifierContext context) =>
            new TupleTypeSpecifier
            {
                element = context.tupleElementDefinition()
                    .Select(ted => ted.Parse(this))
                    .OrderBy(ted=>ted.name)
                    .ToArray(),
            }.WithLocator(context.Locator());


        //    : (qualifier '.')* referentialOrTypeNameIdentifier
        public override TypeSpecifier VisitNamedTypeSpecifier([NotNull] cqlParser.NamedTypeSpecifierContext context)
        {
            // Could be FHIR.Patient.Contact, so the first part is the library name, and the last part(s) are the type name.
            var qualifiers = context.qualifier().Select(q => q.identifier().Parse()!).ToArray();

            var libraryName = qualifiers.FirstOrDefault();
            var typeName = string.Join(".", qualifiers.Skip(1).Append(context.referentialOrTypeNameIdentifier().Parse()));

            TryResolveNamedTypeSpecifier(LibraryBuilder.SymbolTable,
                libraryName, typeName, out var result, out var error, out var warning);

            //TODO: Might need ErrorTypeSpecifier here
            if (result is null)
                result = SystemTypes.AnyType; //new NamedTypeSpecifier($"urn:cql-unknown-type:{libraryName}", typeName);

            // Create a new instance of this NTS so errors & locators can be attached.
            result = new NamedTypeSpecifier
            {
                name = new System.Xml.XmlQualifiedName(result.name.Name),
            };

            if (error is not null)
                result.AddError(error);
            if (warning is not null)
                result.AddError(warning, ErrorType.semantic, ErrorSeverity.warning);

            return result.WithLocator(context.Locator());
        }

        private bool TryResolveNamedTypeSpecifier(ISymbolScope scope,
            string? libraryName,
            string typeName,
            out NamedTypeSpecifier? namedType,
            out string? error,
            out string? warning)
        {
            var success = TryResolveType(scope, libraryName, typeName, out var result, out error, out warning);
            namedType = result?.ToNamedType();
            return success;
        }

        internal ModelType? GetModelType(UsingDefSymbol s, string name) =>
            s.Model.TryGetTypeInfoFor(name, out var typeInfo)
            ? new ModelType(s.Model, typeInfo!)
            : null;

        private bool TryResolveType(ISymbolScope scope,
            string? libraryName,
            string typeName,
            out ModelType? result,
            out string? error,
            out string? warning)
        {
            // If the typename is qualified with a library name, only look in the specified model library.
            if (libraryName is not null)
            {
                warning = null;
                if (scope.TryResolveSymbol(libraryName, out var model))
                {
                    if (model is UsingDefSymbol usingDef)
                    {
                        if (GetModelType(usingDef, typeName) is { } modelType)
                            (result, error) = (modelType, null);
                        else
                            (result, error) = (null, $"There is no type named '{typeName}' in model library {libraryName}.");
                    }
                    else
                    {
                        (result, error) = (null, $"{libraryName} is not a reference to an model library.");
                    }
                }
                else if (TryResolveThroughUsedModel(scope, libraryName, typeName, out result, out warning, out var modelFound))
                    error = null;
                else if (modelFound)
                    (result, error) = (null, $"There is no type named '{typeName}' in model library {libraryName}.");
                else
                    (result, error) = (null, MessageProvider.CouldNotResolveModel(libraryName));

                return error is null;
            }

            var usings = scope.OfType<UsingDefSymbol>();
            // Else, go over all used models to find it. This could mean we find an ambiguous match.
            return TryGetMatchingTypes(usings, typeName, out result, out error, out warning);
        }

        /// <summary>
        /// Resolves a type qualified with the name of a model the library does not use, when a model it does use
        /// maps onto that model: its <c>targetUrl</c> is that model's URL, as QICore and US Core map onto FHIR. The
        /// type is taken from the named model, so the ELM names it in the namespace the used model's <c>using</c> is
        /// written with, and the library needs no <c>using</c> of its own for it in the ELM. The specification requires a
        /// <c>using</c> for every model a library names, so this comes with a warning. A model used only by an
        /// included library does not count: models are not included from referenced libraries.
        /// </summary>
        /// <param name="modelFound">Whether a used model maps onto the named model, so that the model is found even
        /// when it has no type of that name.</param>
        private bool TryResolveThroughUsedModel(ISymbolScope scope,
            string modelName,
            string typeName,
            [NotNullWhen(true)] out ModelType? result,
            out string? warning,
            out bool modelFound)
        {
            modelFound = false;
            foreach (var usingDef in scope.OfType<UsingDefSymbol>())
            {
                if (usingDef.Model.targetUrl is { Length: > 0 } targetUrl
                    && modelProvider.TryGetModelFromUri(targetUrl, out var targetModel,
                        string.IsNullOrEmpty(usingDef.Model.targetVersion) ? null : usingDef.Model.targetVersion)
                    && targetModel.name == modelName)
                {
                    modelFound = true;
                    if (targetModel.TryGetTypeInfoFor(typeName, out var typeInfo))
                    {
                        result = new ModelType(targetModel, typeInfo!);
                        warning = MessageProvider.ModelResolvedThroughUsedModel(modelName, typeName, usingDef.localIdentifier, targetUrl);
                        return true;
                    }
                }
            }

            (result, warning) = (null, null);
            return false;
        }

        internal bool TryGetMatchingTypes(IEnumerable<UsingDefSymbol> usingDefs,
            string typeName, [NotNullWhen(true)] out ModelType? result, out string? error, out string? warning)
        {
            var usings = usingDefs.ToList();
            var matches = usings.Select(include => (include, modelType: GetModelType(include, typeName)))
                    .Where(r => r.modelType is not null).ToList();
            Model.ModelInfo? defaultModel = null;
            string? ambiguity = null;

            // When more than one declared model has the name, the first model the library declares, its default
            // model, takes it if it is one of them, as in the reference translator. The System matches stay, so
            // AmbiguousTypeBehavior still decides between System and that model.
            if (matches.Count(m => !IsSystem(m.include)) > 1
                && usings.FirstOrDefault(u => !IsSystem(u)) is { } firstModel
                && matches.Any(m => m.include == firstModel))
            {
                defaultModel = firstModel.Model;
                ambiguity = MessageProvider.TypeNameDeclaredByMultipleModels(typeName,
                    matches.Where(m => !IsSystem(m.include)).Select(m => $"{m.include.Model.name}.{typeName}"),
                    $"{defaultModel.name}.{typeName}");
                matches = matches.Where(m => IsSystem(m.include) || m.include == firstModel).ToList();
            }

            var success = TrySelectMatch(matches, typeName, out result, out error);

            // The specification calls the name ambiguous; the reference translator takes the default model's type,
            // and so does this one, but it tells the author.
            warning = success && result!.Model == defaultModel ? ambiguity : null;
            return success;
        }

        private static bool IsSystem(UsingDefSymbol usingDef) => usingDef.Model.name == "System";

        private bool TrySelectMatch(List<(UsingDefSymbol include, ModelType? modelType)> matches,
            string typeName, [NotNullWhen(true)] out ModelType? result, out string? error)
        {
            if (matches.Count == 1)
            {
                result = matches[0].modelType!;
                error = null;
                return true;
            }
            else if (matches.Count == 2)
            {
                var behavior = CqlToElmOptions.AmbiguousTypeBehavior ?? AmbiguousTypeBehavior.PreferModel;
                if (behavior == AmbiguousTypeBehavior.PreferSystem)
                {
                    var systemMatches = matches.Where(m => m.include.Model.name == "System").ToArray();
                    if (systemMatches.Length == 1)
                    {
                        result = systemMatches[0].modelType!;
                        error = null;
                        return true;
                    }
                }
                else if (behavior == AmbiguousTypeBehavior.PreferModel)
                {
                    var systemMatches = matches.Where(m => m.include.Model.name != "System").ToArray();
                    if (systemMatches.Length == 1)
                    {
                        result = systemMatches[0].modelType!;
                        error = null;
                        return true;
                    }
                }
                result = null;
                error = MessageProvider.AmbiguousType(typeName, matches.Select(m => $"{m.include.Model.name}.{typeName}").ToArray());
                return false;

            }
            if (matches.Count > 1)
            {
                // Reference behavior when there is a conflict (e.g. FHIR.Quantity, System.Quantity) is to prefer the System type.
                // So, an unqualified Quantity type in a library using FHIR will resolve to System.Quantity.
                var systemMatches = matches.Where(m => m.include.Model.name == "System").ToArray();
                if (systemMatches.Length == 1)
                {
                    result = systemMatches[0].modelType!;
                    error = null;
                    return true;
                }
                else
                {
                    result = null;
                    error = $"Ambiguous type name '{typeName}', found matches in {string.Join(",", matches.Select(m => m.include.localIdentifier))}.";
                    return false;
                }
            }
            else
            {
                result = null;
                error = MessageProvider.NamedTypeRequiredInContext();
                return false;
            }
        }
    }
}
