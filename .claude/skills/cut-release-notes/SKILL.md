---
name: cut-release-notes
description: Prepare a versioned release notes document for the Firely CQL SDK, and the version-bump steps that go with it. Use when the user asks to write, draft, or cut release notes for a new version, or to prepare/cut a release.
---

# Cut release notes

Full process (authoritative source): [Creating Tags and Releases](https://github.com/FirelyTeam/firely-cql-sdk/wiki/Creating-Tags-and-Releases) wiki page. This skill covers everything up to and including the version-bump PR, plus moving the demos to the release once it is on nuget.org. Creating the git tag, the GitHub Release, and approving the NuGet/GitHub Packages deploy are separate, permission-gated steps for a release manager, not something to do as part of this skill.

1. **Decide the version level before writing anything.** Walk **every** trigger in [docs/versioning.md](../../../docs/versioning.md) against the actual release window — that list is canonical and is deliberately not copied here, because a copy drifts and then under-calls a level. Record the level and the trigger that forced it **in the version-bump PR's description**. The release-notes document does not discuss the version level at all — not the level, not the trigger — since `versioning.md` already explains what the digits mean and repeating it per release is verbose. Do not justify the level by what previous releases did; cite the rule in `versioning.md`.
2. Use [docs/releases/release-notes-template.md](../../../docs/releases/release-notes-template.md) as the structure and guidance — follow its `tl;dr` format, product-area grouping, and "Common Items To Check" list.
3. Base the notes on every commit since the previous release tag, and incorporate all relevant content already drafted as fragment files under [docs/releases/vnext/](../../../docs/releases/vnext/README.md#format).
4. Call out exact public type/member/property/method names for API changes. For dependency version bumps, name the version property (e.g. `FirelyNetVersion`) and the old/new value.
5. Save the new document as `docs/releases/release-notes-<version>.md`.
6. Bump `VersionPrefix` (and `VersionSuffix` for a pre-release) in **every** `*.props` file that declares it — currently `cql-sdk.props`. Also update the `## Release Notes` section of `README.md` — it has a line like "This is release version X.Y.Z of the engine." that must stay in sync.
7. **Record `FirelyNetVersion`** (in the root `Directory.Packages.props`, the single source of truth for package versions) against `FhirNetApiVersion` in [Vonk's `Directory.Packages.props` on `develop`](https://github.com/FirelyTeam/Vonk/blob/develop/Directory.Packages.props) — if you have a local Vonk clone, check the FirelyTeam `develop` branch specifically (e.g. `git show upstream/develop:Directory.Packages.props` if `upstream` points at `FirelyTeam/Vonk`, or `git show origin/develop:Directory.Packages.props` if `origin` does), not whatever branch happens to be checked out locally.

   **Finding ours higher than Vonk's is expected and is not a reason to change anything.** The SDK leads: Vonk moves to our version as part of upgrading the CQL SDK, so the two converge at adoption rather than staying equal between releases. Do not "fix" the difference by lowering ours, and do not hold the release for it. The real constraint is a floor at Vonk's adoption moment — `Hl7.Cql.Fhir` declares `Hl7.Fhir.Base >= FirelyNetVersion`, and Vonk pins `Hl7.Fhir.Base` directly, so a lower value there when Vonk bumps `FirelyCqlVersion` is a package downgrade. State the two versions in the notes and move on.
8. **Promote every `PublicAPI.Unshipped.txt` entry to that project's `PublicAPI.Shipped.txt`**, for every project that has pending entries (check all of them — e.g. `find . -path ./submodules -prune -o -name PublicAPI.Unshipped.txt -print`). Leave `#nullable enable` as the only line of each `PublicAPI.Unshipped.txt`.
   - **A `*REMOVED*` entry is not copied.** It deletes the matching line, the same text without the `*REMOVED*` prefix, from that project's `PublicAPI.Shipped.txt`, and is then dropped. This is the public API analyzer's convention. A removal whose line is missing from `PublicAPI.Shipped.txt` means the files have drifted: stop and find out why before going on.
   - **Every other entry** moves to `PublicAPI.Shipped.txt` unchanged.
9. After the new release notes document is written, consolidate all pending content into it — none of it may be left behind:
   - Glob `docs/releases/vnext/*.md` (excluding `README.md`). Fold each fragment's `## Potentially Breaking`, `## Fixes` and `## Performance` bullets into the new document, then delete the fragment file.
     - A bullet's bold component picks the section: `Packager CLI` goes under CQL Packager, `Build tooling` under Demo Projects and Build Tooling, and every other component under CQL SDK.
     - `## Potentially Breaking` goes to that section's `#### Potentially Breaking` or `#### Breaking`.
     - `## Fixes` and `## Performance` go to that section's `#### Improvements`.
   - Link every PR and issue reference in the new document, as the template's guidance says.
   - Tell a PR from an issue with one query, for example `gh api graphql -f query='{repository(owner:"FirelyTeam",name:"firely-cql-sdk"){n1272: issueOrPullRequest(number:1272){__typename}}}'`.
   - Check that no bare `#NNNN` is left.
10. Reset for the next cycle: `docs/releases/vnext-release-notes.md` is already the static pointer doc — leave it as-is.
11. **Finish with `dotnet build Cql-Sdk.slnf -c Release -t:Rebuild`**, which must give 0 warnings and 0 errors. The public API analyzer's RS0016 and RS0017 run only in `Release`, so a `Debug` build does not show a missing or left-over entry from step 8. Then run `CoreTests` and `CqlToElmTests` (the SDK targets `net10.0` only).

## After the release is on nuget.org

12. **Move the demos to the release.** Once the release manager's NuGet deploy has finished and the packages
    resolve from nuget.org, open a PR in FirelyTeam/firely-cql-sdk-demos that sets `CqlSdkVersion` in its
    `Directory.Packages.props` to the released version. If the release raised `FirelyNetVersion`, raise the
    demos' `FirelyNetVersion` to at least the same value: the demos pin `Hl7.Fhir.R4` directly, so a lower
    value makes restore report a package downgrade. Build and test with the commands in that repository's
    CI workflow, then link the PR from the release ticket.

Note: release-note-worthy breaking changes should already be landing as `docs/releases/vnext/` fragments as part of the PRs that introduce them, and features/fixes can be too (see root [CLAUDE.md](../../../CLAUDE.md)) — this skill is about turning that accumulated content into a versioned release, not about discovering entries from scratch.
