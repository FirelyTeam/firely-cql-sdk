# vNext release note fragments

This folder holds one release-note fragment file per pull request, instead of everyone editing a
single shared file and hitting merge conflicts
(see [#1432](https://github.com/FirelyTeam/firely-cql-sdk/issues/1432)).

## When to add one

Same trigger as before: any breaking change must be recorded in the same PR that introduces it —
not deferred to release time. Features and fixes can also be tracked here when they're worth
calling out in the release notes. See the root
[CLAUDE.md](../../../CLAUDE.md) / [copilot-instructions](../../../.github/copilot-instructions/04-development-guidelines.md)
for the exact rule.

## Naming

`<PR-number>-<short-slug>.md`, e.g. `1433-release-note-fragments.md` — use the **PR** number. The
PR number is available as soon as the PR is opened, which is well before merge and early enough for
the fragment to be added. If no PR has been opened yet (the work is still only on a branch), use a slug-only name unlikely
to collide, e.g. `add-benchmark-skill.md`; rename it to `<PR-number>-<slug>.md` once the PR exists.

`README.md` is reserved and is never treated as a fragment.

## Format

Each fragment file uses `##` headings that say what kind of change it is, scoped to only the heading(s) this PR needs:
`## Potentially Breaking`, `## Fixes` or `## Performance`. The versioned release notes
([template](../release-notes-template.md)) group their bullets per component under `####` headings instead, so the
release cut folds each fragment bullet into the template section its component and heading select:

| Fragment heading | Component in the bullet | Section in the versioned release notes |
|---|---|---|
| `## Potentially Breaking` | SDK components | CQL SDK, `#### Potentially Breaking` |
| `## Potentially Breaking` | `Packager CLI` | CQL Packager, `#### Breaking` |
| `## Potentially Breaking` | `Build tooling` | Demo Projects and Build Tooling, `#### Breaking` |
| `## Fixes`, `## Performance` | SDK components | CQL SDK, `#### Improvements` |
| `## Fixes`, `## Performance` | `Packager CLI` | CQL Packager, `#### Improvements` |
| `## Fixes`, `## Performance` | `Build tooling` | Demo Projects and Build Tooling, `#### Improvements` |

New public API goes under `#### New Public API` and dependency bumps under `#### Dependency Updates`; a fragment
mentions them in the bullet text and the release cut lifts them out. An example fragment:

```md
## Fixes

- **Runtime** — `Expand` no longer emits a trailing interval that overshoots the upper
  boundary when `per` does not divide the interval width. ...
  ([#1413](https://github.com/FirelyTeam/firely-cql-sdk/pull/1413))
```

Each bullet opens with the affected SDK component in bold, followed by an em dash and the change. Use `Runtime`,
`Code generator`, `CQL to ELM translation` or `Invocation toolkit`; use `Packager CLI` or `Build tooling` for changes in
those parts. Add the package in parentheses when the change is in a package other than the component name suggests,
for example ``**Runtime (`Hl7.Cql.Fhir`)**``. For a change spanning components, name them together, for example
`**CQL to ELM translation, code generation and runtime**`. The component tells readers whether they need to regenerate
ELM, regenerate C#, or nothing.

Every reference to a PR or an issue is a full Markdown link, such as
`[#1413](https://github.com/FirelyTeam/firely-cql-sdk/pull/1413)` for a PR or
`[#1507](https://github.com/FirelyTeam/firely-cql-sdk/issues/1507)` for an issue, never a bare `#1413`: GitHub does
not link a bare number in a Markdown file.

A PR with both a breaking change and a fix writes both `##` sections in its one fragment file. No
frontmatter or other metadata — the category comes from the `##` heading.

## Which heading drives the version

The `##` heading you choose is the primary input to the next release's version level —
[versioning.md](../../versioning.md) has the rules, which are not repeated here.

The one thing to watch: a `## Fixes` or `## Performance` fragment is not automatically a
no-migration change. [#1568](https://github.com/FirelyTeam/firely-cql-sdk/pull/1568) was filed as
`## Performance` with "no public API change" — both true — yet it changed whether in-place expansion
edits are observed, which forces a MESO bump. If your change moves CQL evaluation results or
`GeneratorToolVersion`, write that in the fragment text and let the release cut decide the level.

## Consolidation

Handled by the [`cut-release-notes`](../../../.claude/skills/cut-release-notes/SKILL.md) skill when a
release is cut: every fragment here gets folded into the versioned release notes document, then
deleted.
