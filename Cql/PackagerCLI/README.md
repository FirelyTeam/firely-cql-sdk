# HL7 CQL Packager

A .NET tool that packages CQL, ELM, and build outputs into a FHIR Library resource.

For documentation on commands, options, and examples see the **[CQL Packager Reference](../../docs/cql-packager.md)**.

## Overview

The HL7 CQL Packager is a utility for converting CQL or ELM into other artifacts, such as C#, .NET assemblies, or FHIR Resources. It performs the following steps:

1. **CQL to ELM Conversion**: Converts CQL files into ELM JSON files. Please read the disclaimer in the help documentation.
2. **ELM to C#**: Compiles ELM JSON files into a typed intermediate representation and prints that as C# source code.
3. **C# to .NET DLL Compilation**: Compiles the generated C# code into .NET assemblies.
4. **Packaging to FHIR Libraries/Measures**: Packages the assembly 
   (and optionally the original CQL, ELM, and C# source code) into a FHIR Library resource, 
   creating one resource per original ELM file. 
   Where applicable, FHIR Measure resources are also generated.

## Getting Started

### Installation

Install the packager tool globally using the following command:

```shell
dotnet tool install Hl7.Cql.Packager --global
```

Add `--prerelease` to install the newest pre-release build instead of the newest stable release.

## Usage

Get help for the command line tool by running any of the following commands:

```shell
cql-package --help
cql-package cql --help
cql-package elm --help
cql-package extract-library-attachments --help
cql-package replace-library-attachments --help
```

### Command Reference

The CQL Packager has the following commands. Every command also takes the logging and profile options below.

**Logging and Profile Options (all commands):**
- `--log-file <path>` - Path of the log file. If not specified, no file logging is performed.
- `--log-append` - Append to existing log file instead of clearing (only relevant when `--log-file` is specified)
- `--console-log-level <level>` - Minimum log level for console output
- `--file-log-level <level>` - Minimum log level for file output (only relevant when `--log-file` is specified)
- `--profile <name>` - Name of the profile to use from the configuration file, e.g. `{App}.{Profile}.appsettings.json`. It can load different settings per library set.

Log levels: `Critical`, `Debug`, `Error`, `Information`, `None`, `Trace`, `Warning`

#### `elm` Command

Start from ELM files and convert to one or more of the following outputs: C#, DLL, PDB, FHIR Resources.

> **⚠️ BREAKING CHANGE (v2.5)**: The default behavior now **preserves subdirectory structure**. Input files in subdirectories 
> will be output to corresponding subdirectories. Use `--flatten-dir-hierarchy` to get the old behavior (all files in the root output directory).

**Usage:** `cql-package elm [options]`

**Required Options:**
- `--elm <directory>` - ELM input directory containing ELM files in JSON format "*.json" (searched recursively in subdirectories)

**Output Options:**
- `--cs <directory>` - C# output directory for generated C# source code files "*.g.cs"
- `--dll <directory>` - DLL output directory for .NET assembly libraries "*.dll"
- `--pdb <directory>` - PDB output directory for portable debug symbol files "*.pdb"
- `--fhir <directory>` - FHIR Resource output directory for Library and Measure files in JSON format
- `--libraries <directory>` - FHIR Libraries output directory (Library-*.json). Must be used with `--measures`. Cannot be combined with `--fhir`.
- `--measures <directory>` - FHIR Measures output directory (Measure-*.json). Must be used with `--libraries`. Cannot be combined with `--fhir`.

**C# Code Generation Options:**
- `--cs-namespace <namespace>` - The C# namespace to use for generated code (e.g., "MyCompany.MyCqlLibraries"). 
  If ommitted, C# types will be generated without a namespace.

**FHIR-specific Options:**
- `--cql <directory>` - CQL input directory (REQUIRED with --fhir, searched recursively in subdirectories)
- `--canonical-root-url <url>` - The root canonical URL output in FHIR library
- `--measure-group-code-system <url>` - The code system URL for the group codes in FHIR measures. When set, each measure group's id is also output as a coding on `Measure.group.code` with this system and the group id as its code (used with `--fhir` or `--measures`)
- `--override-utc-date-time <datetime>` - Override date output in FHIR library
- `--json-pretty` - Output JSON using multiline and indentation (for --fhir)

**Debug Options:**
- `--debug-symbols <None|PortablePdb|Embedded>` - Debug symbol generation:
  - `None` (DEFAULT) - No debug symbols, optimizations enabled
  - `PortablePdb` - Separate PDB files, no optimizations
  - `Embedded` - Debug symbols embedded in DLL with C# source

**Directory Structure Options:**
- `--flatten-dir-hierarchy` - Flatten the output directory structure, ignoring subdirectories from the input. 
  By default (without this flag), subdirectory structure is preserved from input to output directories.

#### `cql` Command

Start from CQL files and convert to one or more of the following outputs: ELM, C#, DLL, PDB, FHIR Resources.

> **⚠️ BREAKING CHANGE (v2.5)**: The default behavior now **preserves subdirectory structure**. Input files in subdirectories 
> will be output to corresponding subdirectories. Use `--flatten-dir-hierarchy` to get the old behavior (all files in the root output directory).

**Usage:** `cql-package cql [options]`

**Required Options:**
- `--cql <directory>` - CQL input directory containing CQL files "*.cql" (searched recursively in subdirectories)

**Output Options:**
- `--elm <directory>` - ELM output directory for generated ELM JSON files
- `--cs <directory>` - C# output directory for generated C# source code files "*.g.cs"
- `--dll <directory>` - DLL output directory for .NET assembly libraries "*.dll"
- `--pdb <directory>` - PDB output directory for portable debug symbol files "*.pdb"
- `--fhir <directory>` - FHIR Resource output directory for Library and Measure files in JSON format
- `--libraries <directory>` - FHIR Libraries output directory (Library-*.json). Must be used with `--measures`. Cannot be combined with `--fhir`.
- `--measures <directory>` - FHIR Measures output directory (Measure-*.json). Must be used with `--libraries`. Cannot be combined with `--fhir`.

**C# Code Generation Options:**
- `--cs-namespace <namespace>` - The C# namespace to use for generated code (e.g., "MyCompany.MyCqlLibraries"). 
  If ommitted, C# types will be generated without a namespace.

**FHIR-specific Options:**
- `--canonical-root-url <url>` - The root canonical URL output in FHIR library
- `--measure-group-code-system <url>` - The code system URL for the group codes in FHIR measures (same as elm command)
- `--override-utc-date-time <datetime>` - Override date output in FHIR library
- `--json-pretty` - Output JSON using multiline and indentation (for --fhir or --elm)

**Debug Options:**
- `--debug-symbols <None|PortablePdb|Embedded>` - Debug symbol generation (same as elm command)

**Directory Structure Options:**
- `--flatten-dir-hierarchy` - Flatten the output directory structure (see details above)

#### `extract-library-attachments` Command

> **⚠️ ALPHA FEATURE**: This command is currently in alpha and its behavior may change in future releases.

Extract attachments from a FHIR Library resource to individual files. This command is useful for extracting embedded CQL, ELM, C#, DLL, and PDB files from packaged FHIR Library resources.

**Usage:** `cql-package extract-library-attachments [options]`

**Required Options:**
- `--library-file <file>` - FHIR Library resource file in JSON format containing embedded attachments

**Output Options** (at least one must be specified):
- `--cql-dir <directory>` - CQL output directory for extracted CQL files "*.cql"
- `--elm-dir <directory>` - ELM output directory for extracted ELM JSON files "*.json"
- `--csharp-dir <directory>` - C# output directory for extracted C# source code files "*.g.cs"
- `--dll-dir <directory>` - DLL output directory for extracted .NET assembly libraries "*.dll"
- `--pdb-dir <directory>` - PDB output directory for extracted portable debug symbol files "*.pdb"

#### `replace-library-attachments` Command

> **⚠️ ALPHA FEATURE**: This command is currently in alpha and its behavior may change in future releases.

Replace or add attachments in an existing FHIR Library resource. This command is useful for updating embedded CQL, ELM, C#, DLL, and PDB files in packaged FHIR Library resources.

**Note**: When replacing the ELM attachment (`--elm-file`), the CQL options parameters in the FHIR Library resource will be automatically overridden with the values from the new ELM file.

**Usage:** `cql-package replace-library-attachments [options]`

**Required Options:**
- `--library-file <file>` - FHIR Library resource file in JSON format to read from

**Output Behavior:**
- If `--library-out-file` is not specified, the `--library-file` will be updated in-place.
- If `--library-out-file` is specified, `--library-file` will be copied to the output location, and the output file will be updated with the new attachments.

**Output Options:**
- `--library-out-file <file>` - Output file for the updated library (optional)

**Attachment Input Options** (at least one must be specified):
- `--cql-file <file>` - CQL file to replace or add as +cql content
- `--elm-file <file>` - ELM JSON file to replace or add as +elm content
- `--csharp-file <file>` - C# source file to replace or add as +csharp content
- `--dll-file <file>` - DLL file to replace or add as +dll content
- `--pdb-file <file>` - PDB file to replace or add as +pdb content

**Formatting Options:**
- `--json-pretty` - Output JSON using multiline and indentation

### ELM Attachment Formatting

Every packaged FHIR `Library` embeds its ELM as an `application/elm+json` attachment. Its formatting is
set in the `Packaging` section of the settings file (there is no command-line flag):

```jsonc
"Packaging": {
  "ElmAttachmentFormatting": "Passthrough"
}
```

- `Passthrough` (default) - embed the ELM as it was read, without reformatting it.
- `Indented` - format the ELM JSON with indentation and line breaks.
- `Compact` - format the ELM JSON without indentation, for a smaller attachment.

All three change formatting only, never content. Where a library was read from a file its JSON is reused,
so none of them rebuilds the ELM from the object graph — that rebuild walks every ELM node through the
polymorphic type resolver and dominated packaging time. A library built in memory is serialized with the
requested indentation. Only `Passthrough` reproduces the source file byte for byte; `Indented` and
`Compact` rewrite the text, so their string escaping may also differ from the source.

Reused JSON is not identical to what serializing the graph produces: it keeps empty collections such as
`annotation` and `signature`, and lacks what serialization adds — `accessLevel` written out explicitly,
and `resultTypeSpecifier` derived from a legacy `type` discriminator. Either form parses back to an
equivalent library through this SDK.

All three normalize line endings to LF, so the attachment does not depend on how the ELM file was checked
out.

This is distinct from `--json-pretty`, which controls indentation of the FHIR resource JSON written out.

See [docs/cql-packager.md](../../docs/cql-packager.md) for the full reference.

### Disclaimer

While this repository includes a .NET-based CQL to ELM converter (accessible via the `cql` command), 
it is currently in an early stage of development and only supports basic CQL translation. 
**It is NOT PRODUCTION READY.**

**The preferred and recommended approach** is to use the mature, battle-tested Java-based CQL to ELM tooling 
to generate ELM files, and then use the `elm` command from this packager to process those ELM files.
(See the [getting started guide](../../docs/getting-started.md) for more information, and the [Java Tooling README](https://github.com/cqframework/clinical_quality_language/blob/master/Src/java/README.md#generate-an-elm-representation-of-cql-logic)).

If you do use the `cql` command and encounter issues with the CQL to ELM conversion, 
please log them in the [Firely CQL SDK issue tracker](https://github.com/FirelyTeam/firely-cql-sdk/issues).

The version of the Java Tooling that is used to generate the ELM files must be compatible with the version of the CQL Packager you are using.
The Java tooling version is configured in `tools/CqlTooling/Java-Dependencies-Vars.ps1` and should be kept in sync with the version referenced in this file's source code.
For more information, see the Disclaimer section in the help documentation when running `cql-package --help`.


### Examples

1. Package ELM into FHIR resources (as indented JSON) and save C# source code:

```shell
cql-package elm --elm input/elm --cql input/cql --fhir output/fhir --cs output/csharp --json-pretty
```

- Packages ELM JSON files from the directory `input/elm` into FHIR Library resources saving them to `output/fhir`.
- The CQL files in `input/cql` are included in the FHIR Library resources, if they match the ELM files by file name.
- An ELM file without a matching CQL file produces no FHIR Library resource, but resolves the includes of the libraries that are packaged.
- The generated C# source code is saved to directory `output/csharp`.
- **Subdirectories are preserved**: If `input/elm` contains `measures/MyMeasure.json`, the output will be `output/fhir/measures/Library-MyMeasure.json`.

2. Package CQL into FHIR resources (as indented JSON) and save C# source code:

```shell
cql-package cql --cql input/cql --fhir output/fhir --cs output/csharp --json-pretty
```

- Packages CQL files from the directory `input/cql` into FHIR Library resources saving them to `output/fhir`.
- **Subdirectories are preserved**: Files are organized in the same subdirectory structure as the input.
- The ELM files are included in the FHIR Library resources, but are not saved to a separate directory.
- The generated C# source code is saved to directory `output/csharp`.
- Read the disclaimer in the help.

3. Flatten directory structure (get old pre-v2.5 behavior):

```shell
cql-package cql --cql input/cql --fhir output/fhir --flatten-dir-hierarchy
```

- Packages all CQL files from `input/cql` and its subdirectories into FHIR Library resources.
- **All output files are placed directly in `output/fhir`**, ignoring the subdirectory structure from input.
- This was the default behavior before v2.5.

4. Package ELM into .NET assembly DLL's, which can be stepped through in a debugger:

```shell
cql-package elm --elm input/elm --dll output/dll --debug-symbols Embedded
```

- Compiles ELM JSON files in the directory `input/elm` into .NET assemblies and saving them to `output/dll`.
- The C# and debugging symbols are embedded in the DLLs. The DLLs are compiled without any optimizations.

4. Package ELM with portable PDB files for debugging:

```shell
cql-package elm --elm input/elm --dll output/dll --pdb output/dll --debug-symbols PortablePdb
```

- Compiles ELM JSON files into .NET assemblies in `output/dll`.
- Creates separate portable PDB files in the same directory for debugging.

5. Set canonical root URL and override date for FHIR resources:

```shell
cql-package elm --elm input/elm --fhir output/fhir --canonical-root-url https://example.org/fhir/ --override-utc-date-time 2024-01-01T00:00:00Z --json-pretty
```

- Packages ELM into FHIR Library resources with a custom canonical root URL.
- Overrides the date timestamp in the generated FHIR resources.
- Outputs pretty-printed JSON.

6. Generate C# code with a custom namespace:

```shell
cql-package elm --elm input/elm --cs output/csharp --cs-namespace MyCompany.MyCqlLibraries
```

- Generates C# source code from ELM files.
- All generated C# classes will be in the `MyCompany.MyCqlLibraries` namespace.
- This is useful for organizing generated code in larger projects or avoiding naming conflicts.

7. Extract all attachments from a FHIR Library resource:

```shell
cql-package extract-library-attachments --library-file Library-MyLibrary.json --cql-dir output/cql --elm-dir output/elm --csharp-dir output/csharp --dll-dir output/dll --pdb-dir output/pdb
```

- Extracts all embedded attachments from the FHIR Library resource file `Library-MyLibrary.json`.
- CQL files are saved to `output/cql` as `*.cql`.
- ELM files are saved to `output/elm` as `*.json`.
- C# source code is saved to `output/csharp` as `*.g.cs`.
- .NET assemblies are saved to `output/dll` as `*.dll`.
- Debug symbols are saved to `output/pdb` as `*.pdb`.

8. Extract only CQL and ELM from a FHIR Library resource:

```shell
cql-package extract-library-attachments --library-file Library-MyLibrary.json --cql-dir output/cql --elm-dir output/elm
```

- Extracts only CQL and ELM attachments from the FHIR Library resource.
- Other attachment types (C#, DLL, PDB) are not extracted.

9. Replace CQL and ELM attachments in a FHIR Library resource (in-place):

```shell
cql-package replace-library-attachments --library-file Library-MyLibrary.json --cql-file UpdatedLibrary.cql --elm-file UpdatedLibrary.json
```

- Updates the FHIR Library resource file `Library-MyLibrary.json` in-place.
- Replaces the existing +cql attachment with content from `UpdatedLibrary.cql`.
- Replaces the existing +elm attachment with content from `UpdatedLibrary.json`.
- The original file is directly modified.

10. Replace attachments while preserving the original (copy to output):

```shell
cql-package replace-library-attachments --library-file Library-Original.json --library-out-file Library-Updated.json --cql-file UpdatedLibrary.cql --elm-file UpdatedLibrary.json
```

- Copies `Library-Original.json` to `Library-Updated.json`.
- Updates `Library-Updated.json` with new CQL and ELM attachments.
- The original file `Library-Original.json` remains unchanged.

11. Replace a single attachment type:

```shell
cql-package replace-library-attachments --library-file Library-MyLibrary.json --elm-file UpdatedLibrary.json
```

- Updates only the +elm attachment in the library.
- All other attachments (CQL, C#, DLL, PDB) remain unchanged.

## Exit Codes

All commands return exit codes to indicate success or failure. Each command's `--help` lists its own codes, which are the ones below.

### `cql` Command Exit Codes

- `0` - Success
- `1` - No CQL libraries found in the CQL input directory
- `3` - No ELM libraries compiled
- `4` - Cannot package: No matching CQL-ELM pairs found
- `5` - No output directories specified
- `7` - If --pdb is specified, then --debug-symbols must be PortablePdb
- `8` - If --pdb is specified, then --dll is required
- `9` - If --debug-symbols is PortablePdb, then (--dll with --pdb) or (--fhir) or (--libraries with --measures) must be specified
- `16` - No CQL libraries converted to ELM
- `17` - Cannot mix --fhir with --libraries or --measures
- `18` - Both --libraries and --measures must be specified together
- `19` - Failed to set up the log file

### `elm` Command Exit Codes

- `0` - Success
- `2` - No ELM libraries found in the ELM input directory
- `3` - No ELM libraries compiled
- `4` - Cannot package: No matching CQL-ELM pairs found
- `5` - No output directories specified
- `6` - CQL directory is required when FHIR output is requested
- `13` - No CQL libraries found in the CQL input directory (when FHIR output is requested)
- `7` - If --pdb is specified, then --debug-symbols must be PortablePdb
- `8` - If --pdb is specified, then --dll is required
- `9` - If --debug-symbols is PortablePdb, then (--dll with --pdb) or (--fhir) or (--libraries with --measures) must be specified
- `17` - Cannot mix --fhir with --libraries or --measures
- `18` - Both --libraries and --measures must be specified together
- `19` - Failed to set up the log file

### `extract-library-attachments` Command Exit Codes

- `0` - Success
- `5` - No output directories specified
- `10` - Library extraction error occurred
- `15` - FHIR Library must have a Name property
- `19` - Failed to set up the log file

### `replace-library-attachments` Command Exit Codes

- `0` - Success
- `11` - No input files specified or one or more input files do not exist
- `12` - Invalid library JSON
- `14` - Invalid FHIR library, missing required Name and Version
- `19` - Failed to set up the log file
- `99` - Unknown error occurred during processing

## Further Reading

This package is part of the [Firely CQL SDK](https://github.com/FirelyTeam/firely-cql-sdk). For getting started, release notes, and contribution guidelines, see the [main README](../../README.md).
