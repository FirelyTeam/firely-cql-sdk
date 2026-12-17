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
                libraryName, typeName, out var result, out var error);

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

            return result.WithLocator(context.Locator());
        }

        private bool TryResolveNamedTypeSpecifier(ISymbolScope scope,
            string? libraryName,
            string typeName,
            out NamedTypeSpecifier? namedType,
            out string? error)
        {
            var success = TryResolveType(scope, libraryName, typeName, out var result, out error);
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
            out string? error)
        {
            // If the typename is qualified with a library name, only look in the specified model library.
            if (libraryName is not null)
            {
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
                else
                    (result, error) = (null, MessageProvider.CouldNotResolveModel(libraryName));

                return error is null;
            }

            var usings = scope.OfType<UsingDefSymbol>();
            // Else, go over all used models to find it. This could mean we find an ambiguous match.
            return TryGetMatchingTypes(usings, typeName, out result, out error);
        }

        internal bool TryGetMatchingTypes(IEnumerable<UsingDefSymbol> usingDefs,
            string typeName, [NotNullWhen(true)] out ModelType? result, out string? error)
        {
            var usings = usingDefs.ToList();
            var matches = usings.Select(include => (include, modelType: GetModelType(include, typeName)))
                    .Where(r => r.modelType is not null).ToList();

            // When more than one declared model has the name, the first model the library declares, its default
            // model, takes it if it is one of them, as in the reference translator. The System matches stay, so
            // AmbiguousTypeBehavior still decides between System and that model.
            if (matches.Count(m => !isSystem(m.include)) > 1
                && usings.FirstOrDefault(u => !isSystem(u)) is { } defaultModel
                && matches.FindIndex(m => m.include == defaultModel) is var defaultIndex and >= 0)
            {
                matches = [.. matches.Where(m => isSystem(m.include)), matches[defaultIndex]];
            }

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

            static bool isSystem(UsingDefSymbol usingDef) => usingDef.Model.name == "System";
        }
    }
}
