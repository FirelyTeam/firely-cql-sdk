# CQL Packager Reference

`cql-package` is a .NET CLI tool that converts CQL or ELM source files into C# code, .NET assemblies, and FHIR Library/Measure resources. It is the engine that drives the ELM tooling stage described in the [build pipeline document](build-pipeline.md).

## Overview

> ⚠️ **Note on CQL-to-ELM:** The built-in CQL-to-ELM compiler (`cql-package cql`) is not as mature as the Java-based [CQL-to-ELM CLI](https://github.com/cqframework/clinical_quality_language). For production use, generate ELM with the Java tooling and run `cql-package elm` instead.

The packager accepts two entry points and produces up to five output artefacts:

```
CQL source files          ELM JSON files
       │                        │
       │  cql-package cql       │  cql-package elm
       │                        │
       ▼                        ▼
 ELM JSON files (optional)      │
       │                        │
       └──────────┬─────────────┘
                  │
                  ▼
        C# source files (*.g.cs)
                  │
                  ▼
        .NET assembly (*.dll / *.pdb)
                  │
                  ▼
        FHIR Library + Measure resources (*.json)
```

Two additional utility commands operate on already-packaged FHIR Library resources:

```
FHIR Library resource  ─────────────────────────────────────────────────────────────┐
                                                                                     │
  cql-package extract-library-attachments   →   CQL / ELM / C# / DLL / PDB files   │
  cql-package replace-library-attachments   →   Updated FHIR Library resource   ◄──┘
```

## Installation

Install globally from NuGet:

```shell
dotnet tool install Hl7.Cql.Packager --global
```

Add `--prerelease` to install the newest pre-release build instead of the newest stable release.

Verify the installation:

```shell
cql-package --version
cql-package --help
```

## Commands

### `elm` — ELM → C# / DLL / FHIR

Reads pre-built ELM JSON files and converts them to one or more outputs.

> **Recommended starting point.** Use the [Java CQL-to-ELM CLI](https://github.com/cqframework/clinical_quality_language) to produce ELM, then use this command to compile and package.

**Usage:** `cql-package elm [options]`

| Option | Required | Description |
|--------|----------|-------------|
| `--elm <dir>` | ✅ | Input directory containing `*.json` ELM files (searched recursively) |
| `--cql <dir>` | ✅ with `--fhir` | CQL source directory; files are matched by versioned identifier and embedded in FHIR Library resources. An ELM library without a matching CQL file is not packaged itself, but it resolves the includes of the libraries that are packaged |
| `--cs <dir>` | | Output directory for generated `*.g.cs` C# source files |
| `--dll <dir>` | | Output directory for compiled `*.dll` .NET assemblies |
| `--pdb <dir>` | | Output directory for `*.pdb` portable debug symbol files (requires `--debug-symbols PortablePdb` and `--dll`) |
| `--fhir <dir>` | | Output directory for FHIR `Library-*.json` and `Measure-*.json` resources |
| `--libraries <dir>` | | FHIR Libraries-only output (use with `--measures`; mutually exclusive with `--fhir`) |
| `--measures <dir>` | | FHIR Measures-only output (use with `--libraries`; mutually exclusive with `--fhir`) |
| `--canonical-root-url <url>` | | Root canonical URL embedded in generated FHIR resources |
| `--measure-group-code-system <url>` | | Code system URL for `Measure.group.code`; when set, each group's id is also emitted as a coding with this system and the group id as its code |
| `--override-utc-date-time <dt>` | | Override the timestamp written into FHIR resources (e.g. `1970-01-01T00:00:00Z` for reproducible builds) |
| `--json-pretty` | | Emit pretty-printed JSON for FHIR output |
| `--cs-namespace <ns>` | | C# namespace for generated code (e.g. `MyCompany.MyCqlLibraries`) |
| `--debug-symbols <mode>` | | `None` (default), `PortablePdb`, or `Embedded` — see [Debug symbols](#debug-symbols) |
| `--flatten-dir-hierarchy` | | Place all outputs in the root output directory, ignoring input subdirectories |

**Example — produce FHIR resources and C# code:**

```shell
cql-package elm \
  --elm  input/elm \
  --cql  input/cql \
  --fhir output/fhir \
  --cs   output/csharp \
  --json-pretty
```

---

### `cql` — CQL → ELM → C# / DLL / FHIR

Reads CQL source files, compiles them to ELM in-process, then continues the same pipeline as the `elm` command.

> ⚠️ **The built-in CQL-to-ELM compiler is NOT production ready.** It supports only basic CQL. For production use, generate ELM with the Java tooling and run `cql-package elm` instead. See the [disclaimer](#disclaimer).

**Usage:** `cql-package cql [options]`

| Option | Required | Description |
|--------|----------|-------------|
| `--cql <dir>` | ✅ | Input directory containing `*.cql` files (searched recursively) |
| `--elm <dir>` | | Output directory for generated ELM `*.json` files |
| `--cs <dir>` | | Output directory for generated `*.g.cs` C# source files |
| `--dll <dir>` | | Output directory for compiled `*.dll` .NET assemblies |
| `--pdb <dir>` | | Output directory for `*.pdb` portable debug symbol files |
| `--fhir <dir>` | | Output directory for FHIR `Library-*.json` and `Measure-*.json` resources |
| `--libraries <dir>` | | FHIR Libraries-only output (use with `--measures`; mutually exclusive with `--fhir`) |
| `--measures <dir>` | | FHIR Measures-only output (use with `--libraries`; mutually exclusive with `--fhir`) |
| `--canonical-root-url <url>` | | Root canonical URL embedded in generated FHIR resources |
| `--measure-group-code-system <url>` | | Code system URL for `Measure.group.code`; when set, each group's id is also emitted as a coding with this system and the group id as its code |
| `--override-utc-date-time <dt>` | | Override the timestamp in generated FHIR resources |
| `--json-pretty` | | Emit pretty-printed JSON for FHIR and ELM output |
| `--cs-namespace <ns>` | | C# namespace for generated code |
| `--debug-symbols <mode>` | | `None` (default), `PortablePdb`, or `Embedded` |
| `--flatten-dir-hierarchy` | | Flatten output directory structure |

**Example:**

```shell
cql-package cql \
  --cql  input/cql \
  --fhir output/fhir \
  --cs   output/csharp \
  --json-pretty
```

---

### `extract-library-attachments` — Unpack a FHIR Library

> ⚠️ **Alpha feature** — behavior may change in future releases.

Extracts embedded attachments (CQL, ELM, C#, DLL, PDB) from a FHIR Library resource into separate files.

**Usage:** `cql-package extract-library-attachments [options]`

| Option | Required | Description |
|--------|----------|-------------|
| `--library-file <file>` | ✅ | Input FHIR Library resource JSON file |
| `--cql-dir <dir>` | at least one | Output directory for extracted `*.cql` files |
| `--elm-dir <dir>` | at least one | Output directory for extracted `*.json` ELM files |
| `--csharp-dir <dir>` | at least one | Output directory for extracted `*.g.cs` C# files |
| `--dll-dir <dir>` | at least one | Output directory for extracted `*.dll` assemblies |
| `--pdb-dir <dir>` | at least one | Output directory for extracted `*.pdb` symbol files |

**Example — extract all attachments:**

```shell
cql-package extract-library-attachments \
  --library-file Library-MyMeasure.json \
  --cql-dir    output/cql \
  --elm-dir    output/elm \
  --csharp-dir output/csharp \
  --dll-dir    output/dll \
  --pdb-dir    output/pdb
```

---

### `replace-library-attachments` — Update a FHIR Library

> ⚠️ **Alpha feature** — behavior may change in future releases.

Replaces or adds specific attachments in an existing FHIR Library resource. If `--library-out-file` is omitted the source file is updated in-place.

> **Note:** Replacing the ELM attachment (`--elm-file`) automatically overwrites the CQL parameter values in the FHIR Library resource with the values from the new ELM file.

**Usage:** `cql-package replace-library-attachments [options]`

| Option | Required | Description |
|--------|----------|-------------|
| `--library-file <file>` | ✅ | FHIR Library resource to read |
| `--library-out-file <file>` | | Write the updated library here (source file is copied and left unchanged) |
| `--cql-file <file>` | at least one | CQL file to embed as `+cql` attachment |
| `--elm-file <file>` | at least one | ELM JSON file to embed as `+elm` attachment |
| `--csharp-file <file>` | at least one | C# file to embed as `+csharp` attachment |
| `--dll-file <file>` | at least one | DLL file to embed as `+dll` attachment |
| `--pdb-file <file>` | at least one | PDB file to embed as `+pdb` attachment |
| `--json-pretty` | | Emit pretty-printed JSON for the output |

**Example — update ELM and keep original file:**

```shell
cql-package replace-library-attachments \
  --library-file     Library-MyMeasure.json \
  --library-out-file Library-MyMeasure-v2.json \
  --elm-file         UpdatedMeasure.json
```

---

## Measure Annotations

A FHIR `Measure-*.json` resource is generated for a library when its CQL carries measure
annotations — `@name: value` tags in comment blocks that the CQL-to-ELM translator copies into the
ELM `annotation` element. See `Cql/CoreTests/Input/LibrarySets/Demo/Cql/MeasureExample.cql` for a complete example.

| Tag | On | Effect |
|-----|----|--------|
| `@measure` | any definition | Enables Measure generation; the value becomes `Measure.title` |
| `@year` | any definition | Measurement year; sets `Measure.effectivePeriod` (required together with `@measure`) |
| `@group` | population/stratifier definitions | Names a measure group (rate) the definition belongs to; repeatable |
| `@population` | population definitions | Population kind (e.g. `initial-population`, `denominator`, `numerator`); combined with each `@group` tag into `Measure.group.population` |
| `@productline` | population definitions | Optional suffix applied to population ids and codes |
| `@stratifier` | stratifier definitions | Adds one stratification dimension per `@group` tag; repeatable |
| `@description` | stratifier definitions | Optional description for the stratifier component |

### Stratifiers

All stratifier-tagged definitions of a group collapse into a single container stratifier
(`<group>-Stratifier`) whose dimensions are `stratifier.component` entries — including when a group
has only one dimension. The container carries only its element id — no `code`, `description`, or
`criteria` — because the FHIR invariant on `Measure.group.stratifier`
(`(code | description | criteria).exists() xor component.exists()`) forbids combining them with
components. The human-readable labels therefore live on the components: each component gets id
`<group>-StratifierComponent-<value>`, a text-only code with the `@stratifier` value (and the
`@description` value as its description), and a `text/cql-identifier` criteria referencing the
definition — display or key on `stratifier.component.code`/`.description`, not on the container.
The definition's return value is the stratum value for the subject; any CQL type is allowed.

Because the dimensions are modelled as components of one stratifier, they form a single
**composite** stratification: a `MeasureReport` stratum is the combination of all the group's
dimension values (one `stratum.component` per dimension), not one independent stratification per
`@stratifier` tag. This is how FHIR defines multi-component stratifiers ("Stratifiers are defined
either as a single criteria, or as a set of component criteria") — see the
[Measure resource definitions](https://hl7.org/fhir/R4/measure-definitions.html) and the
[CQF Measures IG measure conformance page](https://hl7.org/fhir/us/cqfmeasures/measure-conformance.html)
(both mirrored under [/spec/fhir/condensed/](../spec/fhir/README.md)).

```cql
/*
* @group: RateA
* @group: RateB
* @stratifier: Region
*/
define "Region Stratifier":
    Common."Reported region"(Patient)
```

A `@stratifier` tag with an empty value, without any `@group` tag, or duplicated within a group is
an error.

## Common Options

All commands share the following logging and profile options:

| Option | Description |
|--------|-------------|
| `--log-file <path>` | Write log output to this file (no file logging if omitted) |
| `--log-append` | Append to the log file instead of overwriting |
| `--console-log-level <level>` | Minimum log level for console output |
| `--file-log-level <level>` | Minimum log level for file output |
| `--profile <name>` | Name of the profile to use from the configuration file, e.g. `{App}.{Profile}.appsettings.json`; it can load different settings per library set |

Log levels: `Trace`, `Debug`, `Information`, `Warning`, `Error`, `Critical`, `None`

## CQL Models

The models the `cql` command translates against are set in the `Cql` section of the settings file (there
is no command-line flag):

```jsonc
"Cql": {
  "Models": [ "ElmR1", "Fhir401" ]
}
```

| Value | Model |
|-------|-------|
| `ElmR1` | System (ELM R1) — required by every other model |
| `Fhir401` | FHIR 4.0.1 |
| `USCore311` | US Core 3.1.1 |
| `QICore411` | QICore 4.1.1 |
| `USCore610` | US Core 6.1.0 |
| `QICore600` | QICore 6.0.0 |

A library's `using` declaration only resolves when its model is selected here, so a set of libraries
written against QICore 6.0.0 needs `QICore600`, and `USCore610` as well when the set also contains libraries that use US Core 6.1.0.

Select at most one version of each model: `USCore311` and `USCore610` are two versions of the same model, as are
`QICore411` and `QICore600`, and a configuration that selects both is refused before any library is translated.
Libraries written against QICore 4.1.1 and libraries written against QICore 6.0.0 are translated in separate runs.

A model that is not bundled, such as a later US Core version or an organization's own model, is loaded from its
model info XML file with `ModelInfoFiles`, a list of file paths:

```jsonc
"Cql": {
  "Models": [ "ElmR1", "Fhir401" ],
  "ModelInfoFiles": [ "models/uscore-modelinfo-7.0.0.xml", "models/qicore-modelinfo-7.0.0.xml" ]
}
```

Relative paths are resolved against the current directory, not against the settings file that lists them; a
settings file kept next to the Packager executable therefore needs absolute paths. Only the commands that translate
CQL, `cql` and `elm` with FHIR output, read the files.

Each file's model is added to the models selected in `Models`, which must still include `ElmR1`. The models a file
builds on (its `requiredModelInfo`) must be selected too, through `Models` or another file; the order of the list
does not matter. Each model may be selected once: listing a file for a model that `Models` already selects in the
same version is refused, and as for bundled models, at most one version of each model can be selected. A file that
cannot be read, is not a model info, declares no `url` or `version`, or contains a document type declaration stops
the command before any library is translated or any output is written, with a message naming the file.

A model loaded this way is available for translating CQL to ELM. Generating C# (`--cs`, `--dll`, `--fhir`) needs
.NET types for the model's classes; for a model whose types the SDK does not map to .NET types, the C# step fails
with "Cannot resolve type for typeSpecifier".

## ELM Attachment Formatting

Every packaged FHIR `Library` embeds its ELM as an `application/elm+json` attachment. How that JSON is
formatted is set in the `Packaging` section of the settings file (there is no command-line flag):

```jsonc
"Packaging": {
  "ElmAttachmentFormatting": "Passthrough"
}
```

| Value | Effect |
|-------|--------|
| `Passthrough` (default) | Embed the ELM as it was read, without reformatting it |
| `Indented` | Format the ELM JSON with indentation and line breaks |
| `Compact` | Format the ELM JSON without indentation, for a smaller attachment |

All three change formatting only, never content. Where a library was read from a file its JSON is reused —
rewritten only where that is needed — so none of them rebuilds the ELM from the object graph. That rebuild
walks every ELM node through the polymorphic type resolver and dominated packaging time on large library
sets. A library built in memory has no source JSON and is serialized with the requested indentation.

All three normalize line endings to LF, so the attachment does not depend on how the ELM file was checked
out. Beyond that, only `Passthrough` leaves the text alone; `Indented` and `Compact` rewrite it, so their
whitespace and string escaping may differ from the source.

Reused JSON is not identical to what serializing the graph produces: it keeps empty collections such as
`annotation` and `signature` that serialization omits, and it lacks what serialization adds —
`accessLevel` written out explicitly, and `resultTypeSpecifier` derived from a legacy `type`
discriminator. Parsing either form through this SDK yields an equivalent library, since those corrections
are applied on load.

Note that `--json-pretty` is a separate setting: it controls indentation of the FHIR resource JSON that
is written out, not of this embedded attachment.

## Debug Symbols

The `--debug-symbols` option controls how debug information is generated when producing .NET assemblies:

| Mode | Effect |
|------|--------|
| `None` (default) | Optimized compilation, no debug symbols |
| `PortablePdb` | No optimizations; separate `.pdb` files written to `--pdb` directory (requires `--dll`) |
| `Embedded` | No optimizations; C# source and debug symbols embedded directly in the `.dll` — enables step-through debugging without separate files |

## Disclaimer

The `cql` command includes a .NET-based CQL-to-ELM compiler that is **not production ready** and only supports basic CQL. For production use, generate ELM files with the Java-based [CQL-to-ELM CLI](https://github.com/cqframework/clinical_quality_language) and run `cql-package elm`. See the full disclaimer in `cql-package --help`.

The Java tooling version used to generate ELM files must match the version configured in the packager. The expected version is set in `tools/CqlTooling/Java-Dependencies-Vars.ps1` (and `.sh`).

## Further Reading

- [PackagerCLI source and full reference](../Cql/PackagerCLI/README.md)
- [CQL Build Pipeline](build-pipeline.md) — how PackagerCLI integrates into the MSBuild pipeline
- [Getting started](getting-started.md) — prerequisites and first steps
- [cqframework/clinical_quality_language](https://github.com/cqframework/clinical_quality_language) — Java CQL-to-ELM tool
