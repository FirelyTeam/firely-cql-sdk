# Tools

Utility scripts for the Firely CQL SDK.

## Directory Structure

- **CqlTooling/** - MSBuild targets that turn CQL into ELM (Java translator) and ELM into C# and FHIR resources (PackagerCLI)
- **condense_spec/** - CQL Specification HTML to Markdown converter
- **mermaid/** - Mermaid diagram-to-SVG export scripts
- **dqic_sync/** - Compares the vendored CQL conformance test suite against the official upstream suite
- **XsdToCSharpConverter/** - XSD to C# code generation tool
- **XsdToCSharpConverterTests/** - Tests for XSD converter

## Tools

### CqlTooling

MSBuild targets for the CQL-to-measure pipeline. `CqlTooling.Targets.xml` translates CQL to ELM
through the Java `cql-to-elm-cli`, whose JARs Maven downloads into `target/dependency/` from the
versions in `pom.xml`. `ElmTooling.Targets.xml` runs the PackagerCLI from `Cql/PackagerCLI/bin` to
turn ELM into C#, assemblies and FHIR resources.

**Location:** `tools/CqlTooling/`

**Usage:** projects import `packaging-tooling.props` and `packaging-tooling.Targets.xml` from the
repository root, and switch the stages on with `CqlToolingEnabled` and `ElmToolingEnabled`. The
[generate-elm-from-cql](../.claude/skills/generate-elm-from-cql/SKILL.md) skill regenerates test ELM
this way.

**Documentation:** See [CQL Build Pipeline](../docs/build-pipeline.md).

### condense_spec

Converts HL7 specification HTML to Markdown format for AI parsing — `condense_spec.py` for the CQL
spec (converted from a full local site export), `fetch_fhir_page.py` for individual FHIR spec pages
(fetched by URL, since the FHIR spec is too large to vendor wholesale).

**Location:** `tools/condense_spec/`

**Purpose:** Condenses the 40MB CQL spec (1,752 files) into 912KB of clean Markdown (24 files) for easier AI analysis; fetches and condenses FHIR spec pages on demand.

**Usage:**
```bash
python3 tools/condense_spec/condense_spec.py
python3 tools/condense_spec/fetch_fhir_page.py <url> [<url> ...]
```

**Results:**
- CQL: reduces spec from 40MB → 912KB (97.7% reduction), converts 23 HTML files to clean Markdown
- Both: removes CSS, JavaScript, images, navigation
- Output: `spec/cql/condensed/` and `spec/fhir/condensed/`, each with a `README.md` one level up (`spec/cql/README.md`, `spec/fhir/README.md`) recording version/source details and a file index

**Documentation:** See [tools/condense_spec/README.md](condense_spec/README.md) for complete details.

**Created in:** PR for "Experimental - Using AI to verify codebase conformance with CQL spec"; extended in [#1389](https://github.com/FirelyTeam/firely-cql-sdk/issues/1389) to add the FHIR fetch tool

### mermaid

Renders Mermaid diagrams (`.mmd` source files, or inline `` ```mermaid `` fences in a markdown file)
to `.svg`, so docs embed a pre-rendered image instead of relying on the host's inline Mermaid
renderer — GitHub's renderer does not reliably support every Mermaid feature used in this repo's
diagrams (`classDiagram` `namespace` blocks, multi-target `style` directives, custom
`<<stereotype>>` annotations).

**Location:** `tools/mermaid/`

**Purpose:** Keeps Mermaid diagram source (`.mmd`) and its rendered `.svg` artifact in sync as a
committed pair, instead of shipping diagrams as raw fenced code blocks that may not render.

**Usage:**
```bash
pwsh tools/mermaid/export-mermaid-svg.ps1 -MarkdownPath <doc.md> -SourcePath <diagram.mmd> -OutputDir <dir>
tools/mermaid/export-mermaid-svg.sh --markdown-path <doc.md> --source-path <diagram.mmd> --output-dir <dir>
```

**Documentation:** See [tools/mermaid/README.md](mermaid/README.md) for complete details, and the
[generate-svg-from-mermaid](../.claude/skills/generate-svg-from-mermaid/SKILL.md) skill for the
authoring workflow.

**Created in:** [#1399](https://github.com/FirelyTeam/firely-cql-sdk/issues/1399); adapted from
[firely-dqm-libraries](https://github.com/FirelyTeam/firely-dqm-libraries/blob/main/devops/export-mermaid-svg.ps1).
### dqic_sync

Compares `Cql/CqlToElmTests/Input/DQIC/*.xml` against the official CQL test suite
(https://cql.hl7.org/tests.zip) and produces a markdown report of missing/added/modified tests, for
manual review — it does not modify any test files itself.

**Location:** `tools/dqic_sync/`

**Usage:**
```bash
python3 tools/dqic_sync/compare_dqic_tests.py --report-path /tmp/dqic-report.md
```

**Documentation:** See [tools/dqic_sync/README.md](dqic_sync/README.md) for complete details.

**Created in:** [#1389](https://github.com/FirelyTeam/firely-cql-sdk/issues/1389)

---

## Tooling that lives elsewhere

**VSAC expansion completer** — replaces partial (paged) `ValueSet` expansions with complete ones
fetched from VSAC's FHIR `$expand`. It lives at `tools/vsac/complete_expansions.py` in
`Firely.Cql.Sdk.Integration.Runner`, a **private** repository, because the corpus it maintains lives
there and the refresh runs as part of that repository's sync procedure. Created in
[#1562](https://github.com/FirelyTeam/firely-cql-sdk/issues/1562).

---

For detailed information about each tool, see the README file in its respective subdirectory.
