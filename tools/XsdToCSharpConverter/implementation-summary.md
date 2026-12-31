# XSD to C# Converter Tool - Implementation Summary

## Overview

This document summarizes the implementation of the custom XSD to C# converter tool (xsd2cs) for the Firely CQL SDK project. The tool provides a native, cross-platform alternative to Microsoft's legacy `xsd.exe` tool.

## What Was Implemented

### 1. Core Tool Project (`tools/XsdToCSharpConverter`)

A .NET (`net10.0`) console application that implements XSD to C# code generation from scratch:

**Architecture:**
- **Native XSD parsing** using `System.Xml.Schema.XmlSchemaSet`
- **Direct CodeDom generation** using `System.CodeDom` namespace
- **Three-pass generation process**:
  1. Track global elements for XmlRootAttribute
  2. Generate all types while tracking inheritance relationships
  3. Add XmlIncludeAttribute to base classes for derived types

**Key Files:**
- `XsdToCSharpConverter.csproj` - Project file with assembly version 1.0.0
- `Program.cs` - Command-line interface and argument parsing
- `XsdCodeGenerator.cs` - Core code generation logic
- `CommandLineOptions.cs` - Command-line options parsing
- [README.md](README.md) - Comprehensive documentation
- `Properties/launchSettings.json` - VS launch profiles for development

### 2. Features Implemented

#### Feature Support for ELM Schema Requirements

✅ **Complex Types** - Full support including nested types
✅ **Simple Types** - String, int, bool, decimal, etc.
✅ **Enums** - All base types (string, NMTOKEN, etc.) with casing preservation
✅ **Attributes** - XmlAttribute with optional, required, and default values
✅ **Elements** - Single and array elements with proper attributes
✅ **Inheritance** - Base types and derived types with proper hierarchy
✅ **Abstract Types** - XSD abstract="true" generates C# abstract classes

**Note**: This implementation provides all XSD features required for ELM schema generation. It does not implement all xsd.exe features (e.g., DataSet generation, choice constructs) as they are not needed for the ELM use case.

#### Array Handling (Two Patterns)

1. **Array wrapper pattern**: Elements with anonymous complex types containing sequences
   - Example: `usings` containing `def` elements
   - Generates: `[XmlArrayItemAttribute("def", typeof(UsingDef), IsNullable=false)]`

2. **Direct array elements**: Elements that are directly arrays
   - Example: `annotation[]`, `operand[]`
   - Generates: `[XmlElementAttribute("annotation")]`

#### Advanced Features

✅ **DefaultValueAttribute** - Properties with defaults (12 instances in Elm.g.cs)
   - Generates attribute on property
   - Initializes field in constructor with proper type casting
   - Handles enum, bool, numeric, and string defaults

✅ ***Specified Pattern** - Optional value type attributes (148 instances)
   - Generates `[propertyName]Specified` boolean property
   - Marked with `[XmlIgnoreAttribute()]`
   - Only for optional value types without defaults

✅ **XmlIncludeAttribute** - Polymorphic type support (246 instances)
   - Base classes declare all directly derived types
   - Sorted order for consistency
   - Enables PolymorphicTypeResolver for JSON deserialization

✅ **XmlRootAttribute** - Document root types
   - Generated for types referenced by global elements
   - Includes element name, namespace, IsNullable parameter

✅ **Mixed Content** - IsMixed complex types
   - Generates `Text` property with `string[]` type
   - Adds `[XmlTextAttribute()]` for proper serialization

✅ **Type Ordering** - Root element types first, then document order
   - Library class appears first (critical for JSON deserialization)
   - Other types in schema document order

✅ **Code Formatting** - Exact match with xsd.exe
   - Block bracing style (braces on same line)
   - Pragma warning directive before namespace
   - Proper indentation and spacing

✅ **Tool Identification** - GeneratedCodeAttribute with tool name and version
   - `[GeneratedCodeAttribute("xsd2cs", "1.0.0.0")]`
   - Version retrieved from assembly dynamically

### 3. Generation Scripts

Updated scripts in `sdk/src/Hl7.Cql.Elm` directory:

**Current script:**
- `Elm.g.cs-Generate-xsd2cs.cmd` (Windows)
- Auto-builds the tool if needed
- Generates Elm.g.cs from XSD schemas
- Adds appropriate file header

**Original xsd.exe script (for comparison):**
- `Elm.g.cs-Generate-xsd.cmd` - Generates Elm.g.cs.old using xsd.exe
- Kept for validation and comparison purposes

### 4. Comprehensive Test Suite

#### XsdToCSharpConverterTests Project (`tools/XsdToCSharpConverterTests`)

Unit tests validating generated ELM types:
- Round-trip JSON serialization/deserialization
- Loads every library in sdk/tests/Hl7.Cql.CoreTests/Input/LibrarySets/Demo/Elm
- Tests without ElmToolkit dependency
- Robust directory discovery (searches for .sln/.slnx files)

#### ElmSerializerTests (`sdk/tests/Hl7.Cql.CoreTests`)

Fourteen comprehensive tests covering the quirks of the generated code:

1. **Elm_Deserialize_TupleTypeSpecifier** - Basic deserialization
2. **Elm_Deserialize_FhirHelpers** - Full library round-trip
3. **Elm_Deserialize_Deep** - Round-trip of a large library, compared node by node
4. **DeserializeFieldSpecifiedElement** - *Specified pattern validation
5. **Elm_Deserialize_MixedXmlAnnotations** - XML mixed content (annotations)
6. **DefaultValueAttribute_ReturnClauseDistinct_InitializesToTrue** - Bool defaults
7. **DefaultValueAttribute_IncludeDefMediaType_InitializesToApplicationElmXml** - String defaults with DataType
8. **DefaultValueAttribute_EnumAccessLevel_InitializesToPublic** - Enum defaults
9. **XmlElementAttribute_AnnotationArray_GeneratesCorrectly** - Array elements
10. **SpecifiedPattern_FluentAttribute_OnlySerializedWhenSpecified** - *Specified behavior
11. **XmlIncludeAttribute_ExpressionBaseClass_DeclaresAllDerivedTypes** - Polymorphic types
12. **AbstractTypes_Element_IsAbstractClass** - Abstract type generation
13. **TypeOrdering_LibraryClass_IsFirstType** - Type ordering with XmlRootAttribute
14. **GeneratedCodeAttribute_HasCorrectToolNameAndVersion** - Tool identification

### 5. Solution Integration

- Added to `Cql-Sdk-All.slnx` under the "(Internal Tools)" solution folder
- **Not** included in `Cql-Sdk.slnf` (intentionally - it's a dev tool)
- Launch profile "Generate Elm.g.cs" for development testing

## Design Decisions

### Why Native Implementation Instead of Wrapping xsd.exe?

1. **Cross-platform requirement** - xsd.exe only runs on Windows
2. **API availability** - xsd.exe uses .NET Framework-only APIs not available on .NET Core/.NET 5+
3. **Customizability** - Direct control enables future enhancements (nullable annotations, modern C# features)
4. **Maintainability** - CodeDom generation is transparent and easy to modify

### Why Direct Derivations Only for XmlIncludeAttribute?

**xsd.exe approach**: Includes ALL derived types transitively
- If A→B→C, class A has XmlInclude for both B and C
- Results in 756 XmlInclude attributes across all types

**Our approach**: Includes only DIRECT derivations
- If A→B→C, class A has XmlInclude only for B
- Results in 246 XmlInclude attributes
- PolymorphicTypeResolver discovers full hierarchy via reflection
- More maintainable, functionally equivalent

### Code Generation Strategy

Uses three passes to ensure proper attribute generation:

**Pass 1**: Track which types are referenced by global elements
- Identifies document root types (Library, VersionedIdentifier, etc.)
- Prepares for XmlRootAttribute generation

**Pass 2**: Generate all types and track inheritance
- Creates classes, properties, fields
- Tracks base-to-derived relationships
- Adds all attributes except XmlInclude

**Pass 3**: Add XmlIncludeAttribute to base classes
- Iterates through inheritance tracking
- Adds XmlInclude for each derived type
- Sorted for consistency

## Validation Results

### Generated Output

**Attribute counts in `Elm.g.cs`:**
- DefaultValueAttribute: 12 (matches xsd.exe exactly)
- *Specified patterns: 148 (matches xsd.exe exactly)
- XmlIncludeAttribute: 246 (direct) vs 756 (transitive) - both work correctly

**Build results:**
- Compilation: 0 errors ✅

### Runtime Validation

✅ All ElmSerializerTests pass
✅ JSON serialization/deserialization works correctly
✅ XML serialization/deserialization works correctly
✅ PolymorphicTypeResolver discovers type hierarchies properly
✅ Default values initialize correctly in constructors
✅ CqlSdkExamples can load and process ELM JSON files

## Future Enhancement Path

See [Future Enhancements](README.md#future-enhancements) in the README, which holds the one roadmap for the tool.

## Documentation

The documents of the tool:
- [README.md](README.md) - Usage guide and feature documentation
- [reference-source-comparison.md](reference-source-comparison.md) - Detailed comparison with xsd.exe
- [implementation-summary.md](implementation-summary.md) - This document
- [testing-guide.md](testing-guide.md) - Testing procedures and validation
