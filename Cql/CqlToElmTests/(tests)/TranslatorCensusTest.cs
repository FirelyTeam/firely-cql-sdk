/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Hl7.Cql.CodeGeneration.NET.Toolkit;
using Hl7.Cql.CqlToElm.Test.ElmComparison;
using Hl7.Cql.CqlToElm.Toolkit;
using Hl7.Cql.CqlToElm.Toolkit.Extensions;
using Hl7.Cql.CqlToElm.Toolkit.Internal;
using Hl7.Cql.Elm;
using Hl7.Cql.Model;
using Hl7.Cql.Runtime;
using Microsoft.Extensions.Logging.Abstractions;

namespace Hl7.Cql.CqlToElm.Test;

/// <summary>
/// Translates every CQL corpus in the repository with the .NET CQL-to-ELM translator and compares
/// the outcome per library against a committed known-pass file in <c>Input/Census</c>.
/// See <c>Input/Census/README.md</c> for the file formats and how to refresh them.
/// </summary>
[TestClass]
public class TranslatorCensusTest
{
    /// <summary>
    /// The solution filter at the repository root, used to locate the source tree from the test binaries.
    /// </summary>
    private const string RepositoryRootMarker = "Cql-Sdk.slnf";

    /// <summary>
    /// Gets or sets the MSTest context, used to locate the results directory and to attach the report.
    /// </summary>
    public TestContext TestContext { get; set; } = null!;

    /// <summary>
    /// One translator run over one directory of CQL files.
    /// </summary>
    /// <param name="Name">The name of the run; also the stem of its known-pass (or counts) file.</param>
    /// <param name="RelativeDirectory">The directory holding the CQL files, relative to the repository root.</param>
    /// <param name="Models">The bundled models selected in addition to <see cref="CqlToolkitConfig.DefaultCqlModels"/>.</param>
    /// <param name="Confidential">
    /// When <see langword="true"/>, the corpus is licensed content: no library or definition name leaves the machine that
    /// ran the test. Its reports and candidate baselines are written but not attached to the results, and its warnings
    /// and failures give counts and point to the reports instead of naming libraries.
    /// </param>
    /// <param name="InconclusiveWhenAbsent">
    /// When <see langword="true"/>, a missing directory makes the test inconclusive instead of failing it.
    /// </param>
    /// <param name="ReferenceElmDirectory">
    /// The directory holding the reference ELM the Java translator produced for this corpus with these models,
    /// relative to the repository root; <see langword="null"/> when there is none. The ELM of every clean library is
    /// compared with it structurally, and every statement listed in its known-parity file must match its reference.
    /// </param>
    /// <param name="ReferenceTranslatorVersion">
    /// The version of the Java translator that produced the reference ELM, as its <c>CqlToElmInfo</c> annotation
    /// records it, for a corpus that gates parity. A reference file produced by another version, or with other options
    /// than <see cref="ReferenceTranslatorOptions"/> and <see cref="ReferenceSignatureLevel"/>, fails the test, since the
    /// known-parity file describes this reference. A run that gates parity without it fails the test too, since its
    /// reference would then not be checked.
    /// </param>
    /// <param name="BaselineDirectory">
    /// The directory holding the committed baselines of this run, relative to the repository root;
    /// <see langword="null"/> for <c>Input/Census</c> of this test project. A confidential corpus keeps its baselines
    /// next to the corpus, since they name its libraries and definitions.
    /// </param>
    public sealed record CensusCorpus(
        string Name,
        string RelativeDirectory,
        CqlModel[] Models,
        bool Confidential = false,
        bool InconclusiveWhenAbsent = false,
        string? ReferenceElmDirectory = null,
        string? ReferenceTranslatorVersion = null,
        string? BaselineDirectory = null)
    {
        /// <summary>
        /// The committed baseline file name for this run.
        /// </summary>
        public string BaselineFileName => $"{Name}.known-pass.txt";

        /// <summary>
        /// The committed baseline file name for compiling the clean libraries of this run.
        /// </summary>
        public string CompileBaselineFileName => $"{Name}.known-compile.txt";

        /// <summary>
        /// Whether the statements listed in <see cref="ParityBaselineFileName"/> must match the reference ELM.
        /// </summary>
        public bool GatesParity => ReferenceElmDirectory is not null;

        /// <summary>
        /// Where the committed baselines of this run are, as failure messages name it.
        /// </summary>
        public string BaselineLocation => BaselineDirectory ?? "Input/Census";

        /// <summary>
        /// The path of the committed baseline <paramref name="fileName"/> of this run.
        /// </summary>
        public string BaselinePath(DirectoryInfo repositoryRoot, string fileName) =>
            BaselineDirectory is null
                ? Path.Combine(AppContext.BaseDirectory, "Input", "Census", fileName)
                : Path.Combine(repositoryRoot.FullName, BaselineDirectory, fileName);

        /// <summary>
        /// The committed file listing, per statement, the definitions whose ELM matches the reference ELM.
        /// </summary>
        public string ParityBaselineFileName => $"{Name}.known-parity.txt";

        /// <inheritdoc />
        public override string ToString() => Name;
    }

    private static readonly CqlModel[] QiCore411 = [CqlModel.QICore411, CqlModel.USCore311];
    private static readonly CqlModel[] QiCore600 = [CqlModel.QICore600, CqlModel.USCore610];

    /// <summary>
    /// The options every reference ELM was produced with, as its <c>CqlToElmInfo</c> annotation records them.
    /// </summary>
    private const string ReferenceTranslatorOptions = "EnableLocators,EnableResultTypes";

    /// <summary>
    /// The signature level every reference ELM was produced with, as its <c>CqlToElmInfo</c> annotation records it.
    /// </summary>
    private const string ReferenceSignatureLevel = "All";

    /// <summary>
    /// All census runs. Corpora that need QICore are run both without and with the QICore and US Core model infos.
    /// The reference ELM of a corpus is compared only with the run whose models it was produced with; the authoring
    /// corpus has no reference ELM.
    /// </summary>
    public static IEnumerable<object[]> Corpora()
    {
        yield return [new CensusCorpus("demo", "Cql/CoreTests/Input/LibrarySets/Demo/Cql", [], ReferenceElmDirectory: "Cql/CoreTests/Input/LibrarySets/Demo/Elm", ReferenceTranslatorVersion: "5.0.0")];
        yield return [new CensusCorpus("coretests-hl7", "Cql/CoreTests/Input/ELM/HL7", [], ReferenceElmDirectory: "Cql/CoreTests/Input/ELM/HL7", ReferenceTranslatorVersion: "5.0.0")];
        yield return [new CensusCorpus("authoring", "Cql/CqlToElmTests/Input/Census/authoring", [])];
        yield return [new CensusCorpus("authoring-qicore-4.1.1", "Cql/CqlToElmTests/Input/Census/authoring", QiCore411)];
        yield return [new CensusCorpus("dqm-qicore-2025", "Cql/CoreTests/Input/LibrarySets/dqm-content-qicore-2025/Cql", [])];
        yield return [new CensusCorpus("dqm-qicore-2025-qicore-6.0.0", "Cql/CoreTests/Input/LibrarySets/dqm-content-qicore-2025/Cql", QiCore600, ReferenceElmDirectory: "Cql/CoreTests/Input/LibrarySets/dqm-content-qicore-2025/Elm", ReferenceTranslatorVersion: "5.0.0")];
        yield return [new CensusCorpus("hedis", "submodules/firely-cql-sdk-test-corpus/HEDIS/Cql", [], Confidential: true, InconclusiveWhenAbsent: true, ReferenceElmDirectory: "submodules/firely-cql-sdk-test-corpus/HEDIS/Elm", ReferenceTranslatorVersion: "5.0.0", BaselineDirectory: "submodules/firely-cql-sdk-test-corpus/HEDIS/Census")];
    }

    /// <summary>
    /// The display name of a census row.
    /// </summary>
    public static string DisplayName(MethodInfo method, object[] data) => $"TranslatorCensus: {data[0]}";

    /// <summary>
    /// Translates one corpus, writes the report and the candidate baseline as result files, and then
    /// fails when the corpus has regressed against the committed baseline.
    /// </summary>
    [DataTestMethod]
    [DynamicData(nameof(Corpora), DynamicDataSourceType.Method, DynamicDataDisplayName = nameof(DisplayName))]
    public void TranslatorCensus(CensusCorpus corpus)
    {
        var repositoryRoot = new DirectoryInfo(AppContext.BaseDirectory).FindParentDirectoryContaining(RepositoryRootMarker)
                             ?? throw new InvalidOperationException($"Could not find a parent directory of '{AppContext.BaseDirectory}' containing '{RepositoryRootMarker}'.");
        var corpusDirectory = new DirectoryInfo(Path.Combine(repositoryRoot.FullName, corpus.RelativeDirectory));
        var cqlFileCount = CqlFiles(corpusDirectory).Count;

        if (cqlFileCount == 0)
        {
            var message = $"Corpus '{corpus.Name}' has no CQL files in '{corpusDirectory.FullName}'.";
            if (corpus.InconclusiveWhenAbsent)
                Assert.Inconclusive(message);
            Assert.Fail(message);
        }

        var stopwatch = Stopwatch.StartNew();
        var results = Translate(corpusDirectory, corpus.Models);
        stopwatch.Stop();

        var counts = CensusCounts.Of(results);
        var baselinePath = corpus.BaselinePath(repositoryRoot, corpus.BaselineFileName);

        // Write the artifacts before asserting anything, so a regression still leaves the report behind.
        var outputDirectory = Path.Combine(ResultsRoot(), "TranslatorCensus");
        Directory.CreateDirectory(outputDirectory);
        var reportPath = Path.Combine(outputDirectory, $"{corpus.Name}.report.txt");
        File.WriteAllText(reportPath, BuildReport(corpus, cqlFileCount, results, counts, stopwatch.Elapsed));
        var candidatePath = Path.Combine(outputDirectory, corpus.BaselineFileName);
        File.WriteAllText(candidatePath, BuildKnownPassFile(corpus, results));
        // The report and the candidate of a confidential corpus name its libraries, so they stay on the machine that ran the test.
        if (!corpus.Confidential)
        {
            TestContext.AddResultFile(reportPath);
            TestContext.AddResultFile(candidatePath);
        }

        TestContext.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{corpus.Name}: {counts} in {stopwatch.Elapsed.TotalSeconds:F1}s"));
        TestContext.WriteLine($"Report: {reportPath}");
        TestContext.WriteLine($"Candidate baseline: {candidatePath}");

        // An exception in the ELM checks is reported after the census assertions, so it cannot hide a regression.
        ElmCheckSummary? elmCheck = null;
        Exception? elmCheckError = null;
        try
        {
            elmCheck = CheckElm(corpus, repositoryRoot, results, outputDirectory);
        }
        catch (Exception e)
        {
            elmCheckError = e;
        }

        // Compiling the clean libraries is the next level; an exception in it is also reported after the census assertions.
        CompileSummary? compile = null;
        Exception? compileError = null;
        try
        {
            compile = CompileCorpus(corpus, results, outputDirectory);
        }
        catch (Exception e)
        {
            compileError = e;
        }

        // Every file must have an outcome: a file that cannot be loaded is a crash, not a silent omission.
        if (cqlFileCount != counts.Total)
            Assert.Fail($"{corpus.Name}: {cqlFileCount} CQL files, but {counts.Total} outcomes ({counts}); every file must have exactly one outcome. See the report file for details.");

        if (!File.Exists(baselinePath))
            Assert.Fail($"Baseline file '{corpus.BaselineFileName}' is missing from {corpus.BaselineLocation}. Copy the candidate '{candidatePath}' there.");

        CompareKnownPass(corpus, results, baselinePath, reportPath);

        // An exception message can name the files of a confidential corpus.
        if (elmCheckError is not null)
            Assert.Fail(corpus.Confidential
                            ? $"{corpus.Name}: the ELM checks threw {elmCheckError.GetType().Name}."
                            : $"{corpus.Name}: the ELM checks threw {elmCheckError}");

        // The independent checkers are a gate, and so is the structural comparison, per statement.
        var parityBaselinePath = corpus.BaselinePath(repositoryRoot, corpus.ParityBaselineFileName);
        var parityBaseline = corpus.GatesParity && File.Exists(parityBaselinePath) ? ReadParityBaselineLines(parityBaselinePath).ToList() : null;
        var gateFailures = ElmGateFailures(corpus, elmCheck!.Comparison, elmCheck.CheckFailures, elmCheck.CheckedLibraries, parityBaseline);
        if (gateFailures.Count > 0)
            Assert.Fail(string.Join(Environment.NewLine, gateFailures) + Environment.NewLine
                        + $"See {elmCheck.ReportFileName} for details; candidate baselines are in {outputDirectory}.");

        if (compileError is not null)
            Assert.Fail(corpus.Confidential
                            ? $"{corpus.Name}: compiling the clean libraries threw {compileError.GetType().Name}."
                            : $"{corpus.Name}: compiling the clean libraries threw {compileError}");

        var compileBaselinePath = corpus.BaselinePath(repositoryRoot, corpus.CompileBaselineFileName);
        if (!File.Exists(compileBaselinePath))
            Assert.Fail($"Baseline file '{corpus.CompileBaselineFileName}' is missing from {corpus.BaselineLocation}. Copy the candidate '{compile!.CandidatePath}' there.");
        CompareKnownCompile(corpus, compile!.Results, compileBaselinePath, compile.ReportPath);
    }

    /// <summary>
    /// The failures of the ELM gate of one run, each a message; none when it passes. The gate fails when the ELM of a
    /// clean library fails an independent checker (it does not read back as written, cannot be normalized, is not valid
    /// against the ELM schema, has a call whose signature names no single definition, or has a reference that names a
    /// library it does not include). For a run that gates parity it
    /// also fails when the run does not say which translator its reference ELM must come from, when a reference file
    /// cannot be read or declares the same library as another, when the reference ELM came from another translator or
    /// other options, when the known-parity file is missing, when a statement it lists
    /// no longer matches its reference ELM or is no longer compared, and when a matching statement is not listed.
    /// </summary>
    /// <param name="corpus">The run.</param>
    /// <param name="comparison">The comparison with the reference ELM, when the run has reference ELM.</param>
    /// <param name="checkFailures">The independent checkers' findings, per library (see <see cref="CheckLibraries"/>).</param>
    /// <param name="checkedLibraries">The number of clean libraries whose ELM was checked.</param>
    /// <param name="parityBaseline">The lines of the run's known-parity file (see <see cref="ReadParityBaselineLines"/>),
    /// or <see langword="null"/> when it has none.</param>
    internal static IReadOnlyList<string> ElmGateFailures(CensusCorpus corpus, ReferenceComparison? comparison,
        IReadOnlyList<CheckFailure> checkFailures, int checkedLibraries, IReadOnlyList<string>? parityBaseline)
    {
        var failures = new List<string>();
        if (corpus.GatesParity && corpus.ReferenceTranslatorVersion is null)
            failures.Add($"Census run '{corpus.Name}' gates parity, so it must set {nameof(CensusCorpus.ReferenceTranslatorVersion)}.");

        // This failure names no library, so it holds for a confidential corpus too.
        var failedLibraries = checkFailures.Count(f => f.Outcome == Outcome.Clean);
        if (failedLibraries > 0)
            failures.Add($"{corpus.Name}: the ELM of {failedLibraries} of {checkedLibraries} clean libraries does not read back as written, cannot be normalized, is not valid against the ELM schema, has a call whose signature names no single definition, or references a library it does not include.");

        if (!corpus.GatesParity || comparison is null)
            return failures;

        // A reference file that is not indexed is not compared, nor checked against the expected translator.
        if (comparison.ReferenceFileProblems.Count > 0)
            failures.Add($"{corpus.Name}: reference ELM files cannot be read, declare no library, or declare a library another file declares too; none of them is compared."
                         + Details(corpus, comparison.ReferenceFileProblems, "problems with reference files"));

        // The known-parity file describes the reference ELM as it is: a regenerated reference makes it meaningless.
        if (comparison.OracleMismatches.Count > 0)
            failures.Add($"{corpus.Name}: the reference ELM was regenerated; refresh {corpus.ParityBaselineFileName} and the expected translator in TranslatorCensusTest on purpose."
                         + Details(corpus, comparison.OracleMismatches, "reference files"));

        if (parityBaseline is null)
        {
            failures.Add($"{corpus.Name}: baseline file '{corpus.ParityBaselineFileName}' is missing from {corpus.BaselineLocation}. Copy the candidate the test wrote next to its report there.");
            return failures;
        }

        var outcome = CheckParity(parityBaseline, comparison.ByStatement, comparison.ComparisonErrors);
        if (outcome.Failures.Count > 0)
            failures.Add($"{corpus.Name}: statements listed in {corpus.ParityBaselineFileName} no longer match their reference ELM."
                         + Details(corpus, outcome.Failures, "statements"));
        if (outcome.Promoted > 0)
            failures.Add($"{corpus.Name}: {outcome.Promoted} definitions now match their reference ELM but are not listed in {corpus.ParityBaselineFileName}. Copy the candidate {corpus.ParityBaselineFileName} the test wrote next to its report into {corpus.BaselineLocation}.");
        return failures;
    }

    /// <summary>
    /// The outcome of checking a known-parity file against a comparison.
    /// </summary>
    /// <param name="Failures">A line per listed statement that does not match, or is not compared, saying why.</param>
    /// <param name="Promoted">The number of matching statements that are not listed; these fail the gate too, so that the
    /// file stays exact.</param>
    internal sealed record ParityOutcome(IReadOnlyList<string> Failures, int Promoted);

    /// <summary>
    /// Checks the statements listed in a known-parity file against the divergences per statement of a comparison: a
    /// listed statement must be compared and match. A statement of a library whose comparison threw is reported with
    /// the exception.
    /// </summary>
    /// <param name="listed">The keys the known-parity file lists.</param>
    /// <param name="byStatement">The divergences per statement, keyed as in the file.</param>
    /// <param name="comparisonErrors">The libraries whose comparison threw, with the exception.</param>
    internal static ParityOutcome CheckParity(
        IEnumerable<string> listed,
        IReadOnlyDictionary<string, IReadOnlyList<Divergence>> byStatement,
        IReadOnlyDictionary<string, string> comparisonErrors)
    {
        var expected = new HashSet<string>(listed, StringComparer.Ordinal);
        var failures = new List<string>();
        foreach (var key in expected.OrderBy(k => k, StringComparer.Ordinal))
        {
            if (byStatement.TryGetValue(key, out var divergences))
            {
                if (divergences.Count > 0)
                    failures.Add($"{key}: {divergences[0]}{(divergences.Count > 1 ? $" (and {divergences.Count - 1} more)" : "")}");
            }
            else if (comparisonErrors.TryGetValue(key.Split('|')[0], out var error))
            {
                failures.Add($"{key}: the comparison of its library threw {error}");
            }
            else
            {
                failures.Add($"{key}: not compared (the library does not translate cleanly, has no reference ELM, or the statement is gone)");
            }
        }

        return new ParityOutcome(failures, byStatement.Count(p => p.Value.Count == 0 && !expected.Contains(p.Key)));
    }

    private static string BuildKnownParityFile(CensusCorpus corpus, ReferenceComparison comparison)
    {
        var file = new StringBuilder();
        file.AppendLine($"# Statements of the libraries in {corpus.RelativeDirectory} whose .NET-translated ELM matches the reference ELM");
        file.AppendLine($"# in {corpus.ReferenceElmDirectory} after normalization, one per line as <library>|<definition>. A statement is named as the");
        file.AppendLine("# reference names it, a function with its operand types; any other definition after its section, as in parameter:<name>;");
        file.AppendLine($"# <library>|{ElmStructuralDiff.LibraryKey} covers the attributes of the library itself.");
        if (corpus.Models.Length > 0)
            file.AppendLine($"# With models {string.Join(", ", corpus.Models)}.");
        file.AppendLine("# Checked by TranslatorCensusTest: a listed statement that no longer matches fails the test, and so does a");
        file.AppendLine("# matching statement that is not listed.");
        file.AppendLine("# Refresh by copying the candidate file the test writes next to its report over this one; see README.md.");
        foreach (var key in comparison.ByStatement.Where(p => p.Value.Count == 0).Select(p => p.Key))
            file.AppendLine(key);
        return file.ToString();
    }

    /// <summary>
    /// A file whose library declaration cannot be parsed, or whose identifier another file already declares,
    /// gets a crash outcome instead of being left out of the census.
    /// </summary>
    [TestMethod]
    public void TranslatorCensusRecordsUnloadableFilesAsCrashes()
    {
        var directory = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), $"TranslatorCensus-{Guid.NewGuid():N}"));
        try
        {
            File.WriteAllText(Path.Combine(directory.FullName, "a-valid.cql"), "library Valid version '1.0.0'\n\ndefine X: 1\n");
            File.WriteAllText(Path.Combine(directory.FullName, "b-duplicate.cql"), "library Valid version '1.0.0'\n\ndefine Y: 2\n");
            File.WriteAllText(Path.Combine(directory.FullName, "c-malformed.cql"), "this is not a library declaration\n");

            var results = Translate(directory, []);

            Assert.AreEqual(CqlFiles(directory).Count, results.Count);
            var byId = results.ToDictionary(r => r.Id, StringComparer.Ordinal);
            Assert.AreEqual(Outcome.Clean, byId["Valid-1.0.0"].Outcome);
            Assert.AreEqual(Outcome.Crash, byId["b-duplicate.cql"].Outcome);
            StringAssert.Contains(byId["b-duplicate.cql"].Details.Single(), "duplicate library identifier");
            Assert.AreEqual(Outcome.Crash, byId["c-malformed.cql"].Outcome);
            StringAssert.StartsWith(byId["c-malformed.cql"].Details.Single(), "load failed:");
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    /// <summary>
    /// A CQL file is found whatever the case of its extension, and in a hidden directory, on every platform.
    /// </summary>
    [TestMethod]
    public void TranslatorCensusFindsCqlFilesWhateverTheCaseOfTheirExtension()
    {
        var directory = Directory.CreateTempSubdirectory("TranslatorCensus-");
        try
        {
            File.WriteAllText(Path.Combine(directory.FullName, "Upper.CQL"), "library Upper version '1.0.0'\n\ndefine X: 1\n");
            Directory.CreateDirectory(Path.Combine(directory.FullName, ".hidden"));
            File.WriteAllText(Path.Combine(directory.FullName, ".hidden", "Hidden.cql"), "library Hidden version '1.0.0'\n\ndefine X: 1\n");

            Translate(directory, []).Select(r => r.Id).Should().Equal("Hidden-1.0.0", "Upper-1.0.0");
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    /// <summary>
    /// Of two CQL files that declare one library, the first by its path with <c>/</c> is translated and the other is
    /// the duplicate. <c>a/b.cql</c> comes before <c>a1.cql</c> because <c>/</c> sorts before <c>1</c>; by the full
    /// path with <c>\</c> it would come after, so this fails on Windows if the order depends on the separator.
    /// </summary>
    [TestMethod]
    public void TranslatorCensusResolvesDuplicateLibrariesByTheirPathWithSlashes()
    {
        var directory = Directory.CreateTempSubdirectory("TranslatorCensus-");
        try
        {
            Directory.CreateDirectory(Path.Combine(directory.FullName, "a"));
            File.WriteAllText(Path.Combine(directory.FullName, "a", "b.cql"), "library Same version '1.0.0'\n\ndefine X: 1\n");
            File.WriteAllText(Path.Combine(directory.FullName, "a1.cql"), "library Same version '1.0.0'\n\ndefine Y: 2\n");

            var byId = Translate(directory, []).ToDictionary(r => r.Id, StringComparer.Ordinal);

            byId.Keys.Should().BeEquivalentTo("Same-1.0.0", "a1.cql");
            byId["Same-1.0.0"].Outcome.Should().Be(Outcome.Clean);
            byId["a1.cql"].Details.Should().ContainSingle().Which.Should().Contain("already declared in 'a/b.cql'");
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    /// <summary>
    /// A clean library compiles; one that includes a library with translation errors is blocked; one whose ELM cannot
    /// be compiled fails; and one that includes it is a cascade. Through a chain of includes, blocked and cascade name
    /// the library at its root.
    /// </summary>
    [TestMethod]
    public void CompileClassifiesCleanLibrariesByWhyTheyDoNotCompile()
    {
        var directory = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), $"TranslatorCensus-{Guid.NewGuid():N}"));
        try
        {
            File.WriteAllText(Path.Combine(directory.FullName, "a.cql"), "library A version '1.0.0'\n\ndefine X: 1\n");
            File.WriteAllText(Path.Combine(directory.FullName, "b.cql"), "library B version '1.0.0'\n\ninclude A version '1.0.0'\n\ndefine Y: A.X + 1\n");
            File.WriteAllText(Path.Combine(directory.FullName, "broken.cql"), "library Broken version '1.0.0'\n\ndefine X: 1 + 'a'\n");
            File.WriteAllText(Path.Combine(directory.FullName, "c.cql"), "library C version '1.0.0'\n\ninclude Broken version '1.0.0'\n\ndefine Y: 1\n");
            File.WriteAllText(Path.Combine(directory.FullName, "d.cql"), "library D version '1.0.0'\n\ndefine X: 1\n\ndefine Y: X\n");
            File.WriteAllText(Path.Combine(directory.FullName, "e.cql"), "library E version '1.0.0'\n\ninclude D version '1.0.0'\n\ndefine Z: D.X\n");
            File.WriteAllText(Path.Combine(directory.FullName, "f.cql"), "library F version '1.0.0'\n\ninclude E version '1.0.0'\n\ndefine W: E.Z\n");
            File.WriteAllText(Path.Combine(directory.FullName, "g.cql"), "library G version '1.0.0'\n\ninclude C version '1.0.0'\n\ndefine V: 1\n");
            File.WriteAllText(Path.Combine(directory.FullName, "h.cql"), "library H version '1.0.0'\n\ndefine X: 1\n");
            File.WriteAllText(Path.Combine(directory.FullName, "i.cql"), "library I version '1.0.0'\n\ninclude H version '1.0.0'\n\ndefine Y: H.X\n");

            // D translates cleanly; make its ELM uncompilable by pointing Y at a definition that does not exist.
            // H translates cleanly too; make it a library whose ELM could not be written.
            var results = Translate(directory, [])
                          .Select(r => r.Id switch
                          {
                              "D-1.0.0" => r with { ElmJson = WithDanglingExpressionRef(r.ElmJson!) },
                              "H-1.0.0" => r with { ElmJson = null, ElmWriteError = "InvalidOperationException: not writable" },
                              _         => r,
                          })
                          .ToList();

            var byId = Compile(results).ToDictionary(r => r.Id, StringComparer.Ordinal);

            byId.Keys.Should().BeEquivalentTo("A-1.0.0", "B-1.0.0", "C-1.0.0", "D-1.0.0", "E-1.0.0", "F-1.0.0", "G-1.0.0", "H-1.0.0", "I-1.0.0");
            byId["H-1.0.0"].Should().Be(new CompileResult("H-1.0.0", CompileOutcome.Failed, "the ELM could not be written: InvalidOperationException: not writable"));
            byId["I-1.0.0"].Should().Be(new CompileResult("I-1.0.0", CompileOutcome.Blocked, "includes H-1.0.0, whose ELM could not be written or read back"));
            byId["A-1.0.0"].Outcome.Should().Be(CompileOutcome.Compiled);
            byId["B-1.0.0"].Outcome.Should().Be(CompileOutcome.Compiled);
            byId["C-1.0.0"].Should().Be(new CompileResult("C-1.0.0", CompileOutcome.Blocked, "includes Broken-1.0.0, which did not translate cleanly"));
            byId["D-1.0.0"].Outcome.Should().Be(CompileOutcome.Failed);
            byId["D-1.0.0"].Detail.Should().Contain("D-1.0.0").And.Contain("Exception");
            byId["E-1.0.0"].Should().Be(new CompileResult("E-1.0.0", CompileOutcome.Cascade, "includes D-1.0.0, which failed to compile"));
            // Through a chain, the root cause is named, not the library in between.
            byId["F-1.0.0"].Should().Be(new CompileResult("F-1.0.0", CompileOutcome.Cascade, "includes D-1.0.0, which failed to compile"));
            byId["G-1.0.0"].Should().Be(new CompileResult("G-1.0.0", CompileOutcome.Blocked, "includes Broken-1.0.0, which did not translate cleanly"));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    private static string WithDanglingExpressionRef(string elmJson)
    {
        var document = JsonNode.Parse(elmJson, documentOptions: ElmNormalizer.DocumentOptions)!;
        var y = document["library"]!["statements"]!["def"]!.AsArray().Single(d => (string?)d!["name"] == "Y")!;
        y["expression"]!["name"] = "Missing";
        return document.ToJsonString();
    }

    /// <summary>
    /// The detail lines of a failure, each on a line of its own; for a confidential corpus, whose lines name its libraries
    /// or definitions, only how many there are.
    /// </summary>
    internal static string Details(CensusCorpus corpus, IReadOnlyCollection<string> lines, string what) =>
        corpus.Confidential
            ? string.Create(CultureInfo.InvariantCulture, $"{Environment.NewLine}  {lines.Count} {what}; the corpus is confidential, so they are named only in the reports the test wrote on the machine that ran it.")
            : string.Concat(lines.Select(l => Environment.NewLine + "  " + l));

    /// <summary>
    /// The directory the report and candidate baseline are written to: the test results directory
    /// (<c>--results-directory</c>), which is the parent of the run's deployment directory.
    /// MSTest deletes the deployment directory, including <see cref="TestContext.TestRunResultsDirectory"/>,
    /// when every test passes, so files written there would be gone before anyone can copy them.
    /// </summary>
    private string ResultsRoot() =>
        (TestContext.TestRunDirectory is { } runDirectory ? Path.GetDirectoryName(runDirectory) : null)
        ?? TestContext.TestRunResultsDirectory
        ?? AppContext.BaseDirectory;

    /// <summary>
    /// Fails when a listed library is no longer clean or no longer present;
    /// reports clean libraries that are not listed as warnings.
    /// </summary>
    private void CompareKnownPass(CensusCorpus corpus, IReadOnlyList<LibraryResult> results, string baselinePath, string reportPath) =>
        Report(KnownPassCheck(corpus, results, ReadBaselineLines(baselinePath), reportPath));

    /// <summary>
    /// Writes the warnings of a baseline comparison to the test output, and fails the test when it failed.
    /// </summary>
    private void Report(BaselineCheck check)
    {
        foreach (var warning in check.Warnings)
            TestContext.WriteLine(warning);
        if (check.Failure is { } failure)
            Assert.Fail(failure);
    }

    /// <summary>
    /// The result of comparing a run with one of its baselines.
    /// </summary>
    /// <param name="Warnings">The warnings to write to the test output.</param>
    /// <param name="Failure">The failure message, or <see langword="null"/> when the run holds the baseline.</param>
    internal sealed record BaselineCheck(IReadOnlyList<string> Warnings, string? Failure);

    /// <summary>
    /// Compares the translation results with the libraries listed in the known-pass file. For a confidential corpus no
    /// warning or failure names a library: they give counts and point to <paramref name="reportPath"/>.
    /// </summary>
    internal static BaselineCheck KnownPassCheck(CensusCorpus corpus, IReadOnlyList<LibraryResult> results, IEnumerable<string> baseline, string reportPath)
    {
        var expected = new HashSet<string>(baseline, StringComparer.Ordinal);
        var byId = results.ToDictionary(r => r.Id, StringComparer.Ordinal);

        var missing = expected.Where(id => !byId.ContainsKey(id)).OrderBy(id => id, StringComparer.Ordinal).ToList();
        var regressed = expected.Where(byId.ContainsKey).Select(id => byId[id]).Where(r => r.Outcome != Outcome.Clean).OrderBy(r => r.Id, StringComparer.Ordinal).ToList();
        var promoted = results.Where(r => r.Outcome == Outcome.Clean && !expected.Contains(r.Id)).ToList();

        IReadOnlyList<string> warnings = corpus.Confidential
            ? promoted.Count > 0 ? [$"WARNING: {promoted.Count} libraries now translate cleanly but are not listed in {corpus.BaselineFileName}; copy the candidate into {corpus.BaselineLocation}."] : []
            : promoted.Select(r => $"WARNING: {r.Id} now translates cleanly but is not listed in {corpus.BaselineFileName}; add it.").ToList();

        if (missing.Count == 0 && regressed.Count == 0)
            return new(warnings, null);

        var lines = regressed.Select(r => $"{r.Id}: {r.Outcome}: {r.ReportLines.FirstOrDefault()}")
                             .Concat(missing.Select(id => $"{id}: not found in the corpus"))
                             .ToList();
        return new(warnings, $"{corpus.Name}: libraries listed in {corpus.BaselineFileName} no longer translate cleanly."
                             + Details(corpus, lines, "libraries") + (corpus.Confidential ? $" See {reportPath}." : ""));
    }

    /// <summary>
    /// Reads the non-blank, non-comment lines of a baseline file, trimmed.
    /// </summary>
    private static IEnumerable<string> ReadBaselineLines(string path) =>
        File.ReadLines(path)
            .Select(line => line.Trim())
            .Where(line => line.Length > 0 && !line.StartsWith('#'));

    /// <summary>
    /// Reads the keys of a known-parity file: its non-blank lines that do not start with <c>#</c>, as they are, since a
    /// definition name may begin or end with white space. <see cref="File.ReadLines(string)"/> already removes the line
    /// endings, a carriage return included.
    /// </summary>
    internal static IEnumerable<string> ReadParityBaselineLines(string path) =>
        File.ReadLines(path).Where(line => line.Length > 0 && !line.StartsWith('#'));

    #region Translation

    /// <summary>
    /// The outcome of translating one library.
    /// </summary>
    public enum Outcome
    {
        /// <summary>The ELM carries no error-severity annotations.</summary>
        Clean,

        /// <summary>The ELM carries one or more error-severity annotations.</summary>
        Errors,

        /// <summary>Translation threw an exception.</summary>
        Crash,
    }

    /// <summary>
    /// The translation result of one library.
    /// </summary>
    /// <param name="Id">
    /// The library identifier, as <see cref="CqlVersionedLibraryIdentifier.ToString"/> prints it; for a file that
    /// could not be loaded, its path relative to the corpus directory.
    /// </param>
    /// <param name="Outcome">Whether translation was clean, reported errors, or crashed.</param>
    /// <param name="Details">The error messages, or for a crash a single line describing the exception.</param>
    /// <param name="UnspecifiedSeverityCount">The number of annotations without a specified severity, which the error filter treats as info.</param>
    /// <param name="CrashLocation">For a crash, the first stack frame inside the translator, if any.</param>
    /// <param name="ElmJson">The emitted ELM as JSON, for every library that did not crash and could be written.</param>
    /// <param name="ElmWriteError">The exception writing the ELM as JSON threw, for a library that could not be written.</param>
    internal sealed record LibraryResult(
        string Id,
        Outcome Outcome,
        IReadOnlyList<string> Details,
        int UnspecifiedSeverityCount,
        string? CrashLocation = null,
        string? ElmJson = null,
        string? ElmWriteError = null)
    {
        /// <summary>
        /// The details as they appear in the histogram: normalized, and for a crash prefixed and followed by its location.
        /// </summary>
        public IEnumerable<string> HistogramMessages =>
            Outcome == Outcome.Crash
                ? Details.Select(d => $"Crash: {Normalize(d)}{CrashLocation}")
                : Details.Select(Normalize);

        /// <summary>
        /// The details as they appear in the per-library lines of the report.
        /// </summary>
        public IEnumerable<string> ReportLines =>
            Outcome == Outcome.Crash
                ? Details.Select(d => $"{d}{CrashLocation}".ReplaceLineEndings(" "))
                : Details.Select(d => d.ReplaceLineEndings(" "));
    }

    /// <summary>
    /// The CQL files of a corpus directory (see <see cref="FilesWithExtension"/>).
    /// </summary>
    private static IReadOnlyList<FileInfo> CqlFiles(DirectoryInfo directory) => FilesWithExtension(directory, "cql");

    /// <summary>
    /// The files of a directory and its subdirectories with the given extension: the extension is matched
    /// case-insensitively on every platform, as Windows matches it; hidden files are included; a directory that cannot
    /// be read throws, so that no file is left out unseen. They are ordered by <see cref="RelativePath"/>, which does
    /// not depend on the path separator. A missing directory has none. A symbolic link to a directory is followed on
    /// Linux and not on Windows; no corpus has one.
    /// </summary>
    private static IReadOnlyList<FileInfo> FilesWithExtension(DirectoryInfo directory, string extension)
    {
        if (!directory.Exists)
            return [];
        var options = new EnumerationOptions
        {
            RecurseSubdirectories = true, MatchCasing = MatchCasing.CaseInsensitive, AttributesToSkip = 0, IgnoreInaccessible = false,
        };
        return directory.EnumerateFiles($"*.{extension}", options).OrderBy(f => RelativePath(directory, f), StringComparer.Ordinal).ToList();
    }

    /// <summary>
    /// Translates each library in the directory individually, so one exception cannot hide the others.
    /// Returns exactly one result per CQL file: a file that cannot be loaded is a <see cref="Outcome.Crash"/>.
    /// </summary>
    private static IReadOnlyList<LibraryResult> Translate(DirectoryInfo directory, CqlModel[] models)
    {
        var (libraries, results) = LoadLibraries(directory);
        var toolkit = new CqlToolkit(
                          NullLoggerFactory.Instance,
                          new CqlToolkitConfig(Models: CqlToolkitConfig.DefaultCqlModels.Union(models), AmbiguousTypeBehavior: AmbiguousTypeBehavior.PreferModel))
                      .SetBatchProcessExceptionContinuation(BatchProcessExceptionContinuation.Continue);
        toolkit.AddCqlLibraries(libraries);
        var provider = (LibraryBuilderProvider)toolkit.ServiceProvider.GetRequiredService<ILibraryProvider>();

        foreach (var id in libraries.Select(l => l.LibraryIdentifier))
        {
            try
            {
                if (!toolkit.ArtifactsById.ContainsKey(id))
                    throw new InvalidOperationException("the toolkit did not register the library");
                if (!provider.TryResolveLibrary(id, out var builder, out var error))
                    throw new InvalidOperationException($"resolve failed: {error}");

                var elm = builder.Build();
                var annotations = elm.GetErrors();
                var errors = annotations
                             .Where(e => e.errorSeverity != ErrorSeverity.warning && e.errorSeverity != ErrorSeverity.info)
                             .Select(e => e.message ?? "")
                             .ToList();
                var unspecified = annotations.Count(e => !e.errorSeveritySpecified);
                // A library that translates but cannot be written fails the ELM checks, not the translation outcome.
                string? json = null, writeError = null;
                try
                {
                    json = elm.SerializeToJson(writeIndented: false);
                }
                catch (Exception e)
                {
                    writeError = $"{e.GetType().Name}: {e.Message}";
                }

                results.Add(new LibraryResult(id.ToString(), errors.Count == 0 ? Outcome.Clean : Outcome.Errors, errors, unspecified, ElmJson: json, ElmWriteError: writeError));
            }
            catch (Exception e)
            {
                var (description, location) = DescribeCrash(e);
                results.Add(new LibraryResult(id.ToString(), Outcome.Crash, [description], 0, location));
            }
        }

        return results.OrderBy(r => r.Id, StringComparer.Ordinal).ToList();
    }

    /// <summary>
    /// Parses the library declaration of every CQL file in the directory. A file that cannot be parsed, or that
    /// declares an identifier an earlier file already declared, becomes a <see cref="Outcome.Crash"/> result keyed
    /// by its path relative to the directory, so it is counted instead of being dropped. Files are taken in the order
    /// of <see cref="CqlFiles"/>, so the same file is translated, and the same one is the duplicate, on every platform.
    /// </summary>
    private static (List<CqlLibraryString> Libraries, List<LibraryResult> LoadFailures) LoadLibraries(DirectoryInfo directory)
    {
        var libraries = new List<CqlLibraryString>();
        var loadFailures = new List<LibraryResult>();
        var loadedFrom = new Dictionary<CqlVersionedLibraryIdentifier, string>();

        foreach (var file in CqlFiles(directory))
        {
            var relativePath = RelativePath(directory, file);
            CqlLibraryString library;
            try
            {
                library = CqlLibraryString.Parse(File.ReadAllText(file.FullName));
            }
            catch (Exception e)
            {
                var (description, location) = DescribeCrash(e);
                loadFailures.Add(new LibraryResult(relativePath, Outcome.Crash, [$"load failed: {description}"], 0, location));
                continue;
            }

            if (loadedFrom.TryGetValue(library.LibraryIdentifier, out var firstPath))
            {
                loadFailures.Add(new LibraryResult(relativePath, Outcome.Crash, [$"duplicate library identifier '{library.LibraryIdentifier}', already declared in '{firstPath}'"], 0));
                continue;
            }

            loadedFrom.Add(library.LibraryIdentifier, relativePath);
            libraries.Add(library);
        }

        return (libraries, loadFailures);
    }

    /// <summary>
    /// Describes an exception by type and message, and separately by the first stack frame inside the translator.
    /// </summary>
    private static (string Description, string Location) DescribeCrash(Exception exception)
    {
        while (exception is TargetInvocationException { InnerException: { } inner })
            exception = inner;
        if (exception is AggregateException { InnerExceptions.Count: 1 } aggregate)
            exception = aggregate.InnerExceptions[0];

        var frame = new StackTrace(exception, false)
                    .GetFrames()
                    .Select(f => f.GetMethod())
                    .FirstOrDefault(m => m?.DeclaringType?.Namespace?.StartsWith("Hl7.Cql.CqlToElm", StringComparison.Ordinal) == true);
        var location = frame is null ? "" : $" at {frame.DeclaringType!.FullName}.{frame.Name}";
        return ($"{exception.GetType().Name}: {exception.Message}", location);
    }

    #endregion

    #region ELM checks

    /// <summary>
    /// The outcome of the ELM checks of one corpus.
    /// </summary>
    /// <param name="CheckedLibraries">The number of clean libraries whose ELM was checked.</param>
    /// <param name="CheckFailures">The independent checkers' findings, per library that has any.</param>
    /// <param name="ReportFileName">The name of the report file the details are in.</param>
    /// <param name="Comparison">The comparison with the reference ELM, when the corpus has reference ELM.</param>
    private sealed record ElmCheckSummary(int CheckedLibraries, IReadOnlyList<CheckFailure> CheckFailures, string ReportFileName,
        ReferenceComparison? Comparison);

    /// <summary>
    /// The independent checkers' findings for one library.
    /// </summary>
    internal sealed record CheckFailure(string Id, Outcome Outcome, IReadOnlyList<string> Problems);

    /// <summary>
    /// The number of function calls in the clean libraries of a corpus whose signature <see cref="ElmSignatureCheck"/>
    /// checked, and of those it skipped, by why.
    /// </summary>
    /// <param name="Checked">The calls whose signature was checked.</param>
    /// <param name="SkippedWithoutSignature">The calls without a signature.</param>
    /// <param name="SkippedOutsideCorpus">The calls with a signature into a library that is not in the corpus.</param>
    internal readonly record struct SignatureCounts(int Checked, int SkippedWithoutSignature, int SkippedOutsideCorpus)
    {
        /// <inheritdoc />
        public override string ToString() =>
            $"{Checked} checked, {SkippedWithoutSignature} skipped without a signature, {SkippedOutsideCorpus} skipped calling a library outside the corpus";
    }

    /// <summary>
    /// The independent checkers' findings for the libraries of a corpus.
    /// </summary>
    /// <param name="Failures">The findings, per library that has any, in the order of the results.</param>
    /// <param name="NormalizedById">The normalized ELM of each library that could be normalized, by its identifier.</param>
    /// <param name="Signatures">How many calls in the clean libraries the signature check checked and skipped.</param>
    internal sealed record LibraryChecks(IReadOnlyList<CheckFailure> Failures, IReadOnlyDictionary<string, JsonObject> NormalizedById, SignatureCounts Signatures);

    private static ElmOutputCheckers? _elmOutputCheckers;

    /// <summary>
    /// Runs the independent checkers on the ELM of every library that did not crash, and compares the ELM of every
    /// clean library with the reference ELM, if the corpus has any. Writes the results to
    /// <c>&lt;run&gt;.elm-report.txt</c>; for a confidential corpus that report is not attached, and
    /// <c>&lt;run&gt;.elm-counts.txt</c> with only the counts is attached instead.
    /// </summary>
    /// <remarks>
    /// Only the checks of clean libraries count towards the returned summary, which fails the test. The ELM of a
    /// library with translation errors holds placeholders where translation failed, so its findings are reported
    /// but do not fail the test.
    /// </remarks>
    private ElmCheckSummary CheckElm(CensusCorpus corpus, DirectoryInfo repositoryRoot, IReadOnlyList<LibraryResult> results, string outputDirectory)
    {
        var checkers = _elmOutputCheckers ??= new ElmOutputCheckers(Path.Combine(repositoryRoot.FullName, "Cql", "Elm", "Schema"));
        var checks = CheckLibraries(results, checkers.Check);

        var checkedLibraries = results.Count(r => r.Outcome == Outcome.Clean);
        var failedLibraries = checks.Failures.Count(f => f.Outcome == Outcome.Clean);

        var comparison = corpus.ReferenceElmDirectory is { } referenceDirectory
                             ? CompareWithReference(corpus, results, checks.NormalizedById,
                                 IndexReferenceElm(new DirectoryInfo(Path.Combine(repositoryRoot.FullName, referenceDirectory))))
                             : null;

        var reportFileName = $"{corpus.Name}.elm-report.txt";
        var reportPath = Path.Combine(outputDirectory, reportFileName);
        File.WriteAllText(reportPath, BuildElmReport(corpus, checkedLibraries, checks.Failures, checks.Signatures, comparison));
        if (corpus.Confidential)
        {
            var countsPath = Path.Combine(outputDirectory, $"{corpus.Name}.elm-counts.txt");
            File.WriteAllText(countsPath, BuildElmCounts(corpus, checkedLibraries, failedLibraries, checks.Failures.Count - failedLibraries, checks.Signatures, comparison));
            TestContext.AddResultFile(countsPath);
        }
        else
        {
            TestContext.AddResultFile(reportPath);
        }

        TestContext.WriteLine($"ELM report: {reportPath}");
        TestContext.WriteLine($"{corpus.Name}: signatures of function calls in clean libraries: {checks.Signatures}");
        if (comparison is not null)
            TestContext.WriteLine($"{corpus.Name}: {comparison.Summary}");
        if (corpus.GatesParity && comparison is not null)
        {
            var parityCandidatePath = Path.Combine(outputDirectory, corpus.ParityBaselineFileName);
            File.WriteAllText(parityCandidatePath, BuildKnownParityFile(corpus, comparison));
            if (!corpus.Confidential)
                TestContext.AddResultFile(parityCandidatePath);
            TestContext.WriteLine($"Candidate parity baseline: {parityCandidatePath}");
        }

        return new ElmCheckSummary(checkedLibraries, checks.Failures, reportFileName, comparison);
    }

    /// <summary>
    /// Runs the independent checkers on the ELM of every library that did not crash: <paramref name="check"/> on its
    /// JSON, normalization, and the signature check, which follows calls into the corpus's other libraries and so needs
    /// all of them. A library whose ELM could not be written, or cannot be normalized, is reported, never left out.
    /// </summary>
    /// <param name="results">The translation results of the corpus.</param>
    /// <param name="check">The checkers that need no other library: the problems they find in the ELM JSON of one library.</param>
    internal static LibraryChecks CheckLibraries(IReadOnlyList<LibraryResult> results, Func<string, IReadOnlyList<string>> check)
    {
        var (normalizedById, normalizeErrors) = NormalizeAll(results.Where(r => r.Outcome != Outcome.Crash && r.ElmJson is not null).Select(r => (r.Id, r.ElmJson!)));
        var clean = results.Where(r => r.Outcome == Outcome.Clean).Select(r => r.Id).ToHashSet(StringComparer.Ordinal);

        var signatureProblems = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
        var signatures = new SignatureCounts();
        foreach (var (id, library) in normalizedById)
        {
            var result = ElmSignatureCheck.Check(library, id, normalizedById);
            if (result.Problems.Count > 0)
                signatureProblems[id] = result.Problems.Select(problem => $"signature: {problem}").ToList();
            if (clean.Contains(id))
                signatures = new SignatureCounts(signatures.Checked + result.Checked,
                    signatures.SkippedWithoutSignature + result.SkippedWithoutSignature,
                    signatures.SkippedOutsideCorpus + result.SkippedOutsideCorpus);
        }

        var failures = new List<CheckFailure>();
        foreach (var result in results.Where(r => r.Outcome != Outcome.Crash))
        {
            IReadOnlyList<string> problems = result.ElmJson is { } json ? check(json) : [$"writer: {result.ElmWriteError}"];
            if (normalizeErrors.TryGetValue(result.Id, out var normalizeError))
                problems = [.. problems, $"normalize: {normalizeError}"];
            if (signatureProblems.TryGetValue(result.Id, out var libraryProblems))
                problems = [.. problems, .. libraryProblems];
            if (problems.Count > 0)
                failures.Add(new CheckFailure(result.Id, result.Outcome, problems));
        }

        return new LibraryChecks(failures, normalizedById, signatures);
    }

    /// <summary>
    /// The normalized ELM of each library that can be normalized, by its identifier, and the exception for each library
    /// that cannot, which <see cref="CheckLibraries"/> reports as a check failure of that library.
    /// </summary>
    internal static (IReadOnlyDictionary<string, JsonObject> Normalized, IReadOnlyDictionary<string, string> Errors) NormalizeAll(IEnumerable<(string Id, string ElmJson)> libraries)
    {
        var normalizedById = new Dictionary<string, JsonObject>(StringComparer.Ordinal);
        var errors = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (id, json) in libraries)
        {
            try
            {
                normalizedById[id] = ElmNormalizer.NormalizeLibraryJson(json);
            }
            catch (Exception e)
            {
                errors[id] = $"{e.GetType().Name}: {e.Message}";
            }
        }

        return (normalizedById, errors);
    }

    /// <summary>
    /// The structural comparison of a corpus with its reference ELM.
    /// </summary>
    /// <param name="Divergences">The divergences of each compared library, by library identifier.</param>
    /// <param name="NoReference">The clean libraries for which the reference directory holds no ELM.</param>
    /// <param name="NotCompared">The libraries that are not compared because they did not translate cleanly, or
    /// because their ELM could not be written.</param>
    /// <param name="ComparisonErrors">The clean libraries whose comparison threw, with the exception.</param>
    /// <param name="ByStatement">The divergences of each compared library per statement, keyed as in the
    /// known-parity file (see <see cref="ParityKey"/>), with an entry for every definition.</param>
    /// <param name="OracleMismatches">The reference files that the expected Java translator did not produce with the
    /// expected options, with what their <c>CqlToElmInfo</c> annotation records instead.</param>
    /// <param name="Rewrites">For each compared library, the number of nodes each known difference rewrote, by its name:
    /// in this translator's ELM and in the reference ELM.</param>
    /// <param name="ReferenceFileProblems">The reference files that could not be indexed: a file that cannot be read or
    /// declares no library identifier, or a library that more than one file declares (see <see cref="IndexReferenceElm"/>).</param>
    internal sealed record ReferenceComparison(
        IReadOnlyDictionary<string, IReadOnlyList<Divergence>> Divergences,
        IReadOnlyList<string> NoReference,
        int NotCompared,
        IReadOnlyDictionary<string, string> ComparisonErrors,
        IReadOnlyDictionary<string, IReadOnlyList<Divergence>> ByStatement,
        IReadOnlyList<string> OracleMismatches,
        IReadOnlyDictionary<string, IReadOnlyDictionary<string, (int Actual, int Reference)>> Rewrites,
        IReadOnlyList<string> ReferenceFileProblems)
    {
        public int MatchingStatements => ByStatement.Count(p => p.Value.Count == 0);

        /// <summary>
        /// The keys of <see cref="ByStatement"/> that name a statement, not another definition or the library itself.
        /// </summary>
        private IEnumerable<KeyValuePair<string, IReadOnlyList<Divergence>>> Statements =>
            ByStatement.Where(p => ElmStructuralDiff.IsStatementKey(p.Key[(p.Key.IndexOf('|') + 1)..]));

        public int Total(DivergenceKind kind) => Divergences.Values.Sum(list => list.Count(d => d.Kind == kind));

        public int IdenticalLibraries => Divergences.Values.Count(list => list.Count == 0);

        /// <summary>
        /// The number of nodes a known difference rewrote in all compared libraries: in this translator's ELM and in
        /// the reference ELM.
        /// </summary>
        public (int Actual, int Reference) TotalRewrites(string difference) =>
            (Rewrites.Values.Sum(r => r.GetValueOrDefault(difference).Actual), Rewrites.Values.Sum(r => r.GetValueOrDefault(difference).Reference));

        public string Summary =>
            $"{Divergences.Count} libraries compared with the reference ELM, {IdenticalLibraries} identical, "
            + $"{Divergences.Values.Sum(list => list.Count)} divergences ("
            + string.Join(", ", Enum.GetValues<DivergenceKind>().Select(kind => $"{kind} {Total(kind)}"))
            + $"); {NoReference.Count} without reference ELM, {NotCompared} not clean or not written, "
            + $"{ComparisonErrors.Count} failed to compare; {Statements.Count(p => p.Value.Count == 0)} of {Statements.Count()} statements "
            + $"and {MatchingStatements} of {ByStatement.Count} definitions match";
    }

    /// <summary>
    /// The key of a definition in a known-parity file: the library and the definition as
    /// <see cref="ElmStructuralDiff.CompareByDefinition"/> names it: a statement as the reference names it
    /// (<see cref="ElmNormalizer.DisplayKey"/>), any other definition after its section, or
    /// <see cref="ElmStructuralDiff.LibraryKey"/> for the attributes of the library itself.
    /// </summary>
    private static string ParityKey(string libraryId, string statement) => $"{libraryId}|{statement}";

    /// <summary>
    /// Adds the divergences per definition of one library to those of the corpus, keyed by <see cref="ParityKey"/>.
    /// Two definitions can share a key; their divergences are merged, so a divergence is never lost.
    /// </summary>
    internal static void AddByStatement(IDictionary<string, IReadOnlyList<Divergence>> byStatement, string libraryId,
        IReadOnlyDictionary<string, IReadOnlyList<Divergence>> perStatement)
    {
        foreach (var (statement, statementDivergences) in perStatement)
        {
            var key = ParityKey(libraryId, statement);
            byStatement[key] = byStatement.TryGetValue(key, out var earlier) ? [.. earlier, .. statementDivergences] : statementDivergences;
        }
    }

    /// <summary>
    /// Compares the ELM of every clean library of a corpus with its reference ELM, after normalizing both and rewriting
    /// the known differences on both sides.
    /// </summary>
    /// <param name="corpus">The run.</param>
    /// <param name="results">The translation results of the corpus.</param>
    /// <param name="normalizedById">The normalized ELM of the libraries (see <see cref="CheckLibraries"/>).</param>
    /// <param name="referenceIndex">The reference ELM of the corpus (see <see cref="IndexReferenceElm"/>).</param>
    internal static ReferenceComparison CompareWithReference(CensusCorpus corpus, IReadOnlyList<LibraryResult> results,
        IReadOnlyDictionary<string, JsonObject> normalizedById, ReferenceIndex referenceIndex)
    {
        var references = referenceIndex.Files;
        var divergences = new SortedDictionary<string, IReadOnlyList<Divergence>>(StringComparer.Ordinal);
        var byStatement = new SortedDictionary<string, IReadOnlyList<Divergence>>(StringComparer.Ordinal);
        var rewrites = new SortedDictionary<string, IReadOnlyDictionary<string, (int Actual, int Reference)>>(StringComparer.Ordinal);
        var noReference = new List<string>();
        var errors = new SortedDictionary<string, string>(StringComparer.Ordinal);
        var oracleMismatches = new List<string>();
        foreach (var (id, read) in references.OrderBy(r => r.Key, StringComparer.Ordinal))
        {
            if (corpus.ReferenceTranslatorVersion is null)
                break;
            var info = ReferenceTranslatorInfo(read());
            if (info != (corpus.ReferenceTranslatorVersion, ReferenceTranslatorOptions, ReferenceSignatureLevel))
                oracleMismatches.Add($"{id}: translator {info.Version ?? "?"}, options {info.Options ?? "?"}, signatures {info.SignatureLevel ?? "?"}");
        }

        foreach (var result in results.Where(r => r.Outcome == Outcome.Clean && r.ElmJson is not null))
        {
            if (!references.TryGetValue(result.Id, out var readReference))
            {
                noReference.Add(result.Id);
                continue;
            }

            try
            {
                // The known differences are shapes that mean the same: both sides are rewritten into one of them.
                var actualRewrites = new Dictionary<string, int>(StringComparer.Ordinal);
                var referenceRewrites = new Dictionary<string, int>(StringComparer.Ordinal);
                var actual = KnownDifferences.Apply(normalizedById.TryGetValue(result.Id, out var normalized) ? normalized : ElmNormalizer.NormalizeLibraryJson(result.ElmJson!), rewrites: actualRewrites);
                var reference = KnownDifferences.Apply(ElmNormalizer.NormalizeLibraryJson(readReference()), rewrites: referenceRewrites);
                var perStatement = ElmStructuralDiff.CompareByDefinition(actual, reference);
                divergences.Add(result.Id, perStatement.Values.SelectMany(d => d).ToList());
                AddByStatement(byStatement, result.Id, perStatement);
                rewrites.Add(result.Id, actualRewrites.Keys.Union(referenceRewrites.Keys)
                                                      .ToDictionary(name => name, name => (actualRewrites.GetValueOrDefault(name), referenceRewrites.GetValueOrDefault(name)), StringComparer.Ordinal));
            }
            catch (Exception e)
            {
                // A library that cannot be compared is reported; its statements are absent, so a listed one fails.
                errors.Add(result.Id, $"{e.GetType().Name}: {e.Message}");
            }
        }

        return new ReferenceComparison(divergences, noReference, results.Count(r => r.Outcome != Outcome.Clean || r.ElmJson is null), errors, byStatement, oracleMismatches, rewrites,
            referenceIndex.Problems);
    }

    /// <summary>
    /// The translator version, options and signature level that the <c>CqlToElmInfo</c> annotation of a reference ELM
    /// file records, each <see langword="null"/> when it records none.
    /// </summary>
    private static (string? Version, string? Options, string? SignatureLevel) ReferenceTranslatorInfo(string json)
    {
        var annotations = JsonNode.Parse(json, documentOptions: ElmNormalizer.DocumentOptions)?["library"]?["annotation"] as JsonArray;
        var info = annotations?.FirstOrDefault(a => ElmNormalizer.TypeName(a) == "CqlToElmInfo");
        return ((string?)info?["translatorVersion"], (string?)info?["translatorOptions"], (string?)info?["signatureLevel"]);
    }

    /// <summary>
    /// The reference ELM of a corpus, and the files that cannot be indexed.
    /// </summary>
    /// <param name="Files">The reference ELM JSON of each library that exactly one file declares, by library
    /// identifier, read on demand.</param>
    /// <param name="Problems">A line per file that cannot be read or declares no library identifier, and per library
    /// that more than one file declares, naming the files by their path in the directory. None of these files is
    /// compared, and any problem fails the census.</param>
    internal sealed record ReferenceIndex(IReadOnlyDictionary<string, Func<string>> Files, IReadOnlyList<string> Problems);

    /// <summary>
    /// Indexes the ELM JSON files of a directory by the library identifier they declare, as the census names libraries.
    /// A library that more than one file declares has no entry, since picking one would depend on the order of the
    /// paths, which differs between platforms.
    /// </summary>
    internal static ReferenceIndex IndexReferenceElm(DirectoryInfo directory)
    {
        var problems = new List<string>();
        var declared = new List<(string Id, FileInfo File)>();
        foreach (var file in FilesWithExtension(directory, "json"))
        {
            try
            {
                var identifier = JsonNode.Parse(File.ReadAllText(file.FullName), documentOptions: ElmNormalizer.DocumentOptions)?["library"]?["identifier"];
                if (identifier?["id"] is not JsonValue nameValue || !nameValue.TryGetValue<string>(out var name))
                {
                    problems.Add($"{RelativePath(directory, file)}: declares no library identifier");
                    continue;
                }

                var version = identifier["version"] is JsonValue versionValue && versionValue.TryGetValue<string>(out var v) ? v : null;
                declared.Add((CqlVersionedLibraryIdentifier.ParseFromIdentifierAndVersion(name, version).ToString(), file));
            }
            catch (Exception e) when (e is System.Text.Json.JsonException or ArgumentException or FormatException or InvalidOperationException or IOException or UnauthorizedAccessException)
            {
                problems.Add($"{RelativePath(directory, file)}: cannot be read: {e.GetType().Name}: {e.Message.ReplaceLineEndings(" ")}");
            }
        }

        var byId = declared.GroupBy(d => d.Id, d => d.File, StringComparer.Ordinal).OrderBy(g => g.Key, StringComparer.Ordinal).ToList();
        foreach (var duplicate in byId.Where(g => g.Count() > 1))
            problems.Add($"{duplicate.Key}: declared by {duplicate.Count()} files: {string.Join(", ", duplicate.Select(f => RelativePath(directory, f)))}");

        return new ReferenceIndex(
            byId.Where(g => g.Count() == 1).ToDictionary(g => g.Key, g => (Func<string>)(() => File.ReadAllText(g.Single().FullName)), StringComparer.Ordinal),
            problems);
    }

    /// <summary>
    /// The path of a file in a directory, with <c>/</c> as the separator on every platform.
    /// </summary>
    private static string RelativePath(DirectoryInfo directory, FileInfo file) =>
        Path.GetRelativePath(directory.FullName, file.FullName).Replace(Path.DirectorySeparatorChar, '/');

    /// <summary>
    /// The most divergences listed per library in the report; the counts per kind cover all of them.
    /// </summary>
    private const int MaxListedDivergences = 100;

    private static string BuildElmReport(CensusCorpus corpus, int checkedLibraries, IReadOnlyList<CheckFailure> checkFailures, SignatureCounts signatures, ReferenceComparison? comparison)
    {
        var report = new StringBuilder();
        report.AppendLine($"# ELM checks: {corpus.Name}");
        report.AppendLine($"Directory: {corpus.RelativeDirectory}");
        report.AppendLine($"Reference ELM: {corpus.ReferenceElmDirectory ?? "(none)"}");
        report.AppendLine();

        report.AppendLine("## Independent checkers (read back by the Hl7.Cql.Elm reader, valid against the ELM schema, signatures naming one definition, references naming an included library)");
        var clean = checkFailures.Where(f => f.Outcome == Outcome.Clean).ToList();
        var withErrors = checkFailures.Where(f => f.Outcome != Outcome.Clean).ToList();
        report.AppendLine($"Clean libraries checked: {checkedLibraries}, failed: {clean.Count}");
        AppendCheckFailures(report, clean);
        report.AppendLine($"Libraries with translation errors that fail a check (reported, not failing the test): {withErrors.Count}");
        AppendCheckFailures(report, withErrors);
        report.AppendLine($"Signatures of function calls in clean libraries: {signatures}");

        report.AppendLine();
        report.AppendLine("## Structural comparison with the reference ELM (gated per definition by the known-parity file, where the run has one)");
        if (comparison is null)
        {
            report.AppendLine("This corpus has no reference ELM.");
            return report.ToString();
        }

        report.AppendLine(comparison.Summary);
        foreach (var id in comparison.NoReference)
            report.AppendLine($"No reference ELM: {id}");
        foreach (var problem in comparison.ReferenceFileProblems)
            report.AppendLine($"Reference file not indexed: {problem}");
        foreach (var (id, error) in comparison.ComparisonErrors)
            report.AppendLine($"Failed to compare: {id}: {error.ReplaceLineEndings(" ")}");
        report.AppendLine();

        report.AppendLine("### Histogram (libraries, occurrences, kind, property, normalized detail)");
        var histogram = comparison.Divergences
                                  .SelectMany(entry => entry.Value.Select(d => (Id: entry.Key, Key: $"{d.Kind}: {LastProperty(d.Path)}: {Normalize(d.Detail)}")))
                                  .GroupBy(x => x.Key, StringComparer.Ordinal)
                                  .Select(g => (Key: g.Key, Libraries: g.Select(x => x.Id).Distinct(StringComparer.Ordinal).Count(), Occurrences: g.Count()))
                                  .OrderByDescending(x => x.Libraries)
                                  .ThenByDescending(x => x.Occurrences)
                                  .ThenBy(x => x.Key, StringComparer.Ordinal);
        foreach (var (key, libraries, occurrences) in histogram)
            report.AppendLine(CultureInfo.InvariantCulture, $"{libraries,5} {occurrences,6}  {key}");
        report.AppendLine();

        report.AppendLine("### Known differences rewritten (library: known difference, nodes rewritten in this translator's ELM / in the reference ELM)");
        foreach (var difference in KnownDifferences.All)
        {
            var (actualTotal, referenceTotal) = comparison.TotalRewrites(difference.Name);
            report.AppendLine(CultureInfo.InvariantCulture, $"All libraries: {difference.Name} {actualTotal} / {referenceTotal}");
        }

        foreach (var (id, libraryRewrites) in comparison.Rewrites.Where(r => r.Value.Count > 0))
            report.AppendLine($"{id}: {string.Join(", ", libraryRewrites.OrderBy(r => r.Key, StringComparer.Ordinal).Select(r => $"{r.Key} {r.Value.Actual} / {r.Value.Reference}"))}");
        report.AppendLine();

        report.AppendLine("### Libraries");
        foreach (var (id, divergences) in comparison.Divergences)
        {
            var perKind = string.Join(", ", divergences.GroupBy(d => d.Kind).OrderBy(g => g.Key).Select(g => $"{g.Key} {g.Count()}"));
            report.AppendLine($"{id}: {divergences.Count}{(divergences.Count > 0 ? $" ({perKind})" : "")}");
            foreach (var divergence in divergences.Take(MaxListedDivergences))
                report.AppendLine($"         {divergence.ToString().ReplaceLineEndings(" ")}");
            if (divergences.Count > MaxListedDivergences)
                report.AppendLine($"         … {divergences.Count - MaxListedDivergences} more");
        }

        return report.ToString();
    }

    /// <summary>
    /// The last property of a divergence path, without indexes or definition names:
    /// <c>statements[X].expression.operand[0]</c> gives <c>operand</c>. A definition key may itself hold brackets and
    /// dots, such as the operand types of a function, so only a dot outside brackets separates properties.
    /// </summary>
    private static string LastProperty(string path)
    {
        var depth = 0;
        var start = 0;
        for (var i = path.Length - 1; i >= 0; i--)
        {
            if (path[i] == ']')
                depth++;
            else if (path[i] == '[')
                depth--;
            else if (path[i] == '.' && depth == 0)
            {
                start = i + 1;
                break;
            }
        }

        var segment = path[start..];
        var bracket = segment.IndexOf('[');
        return bracket < 0 ? segment : segment[..bracket];
    }

    private static void AppendCheckFailures(StringBuilder report, IEnumerable<CheckFailure> failures)
    {
        foreach (var failure in failures)
        {
            report.AppendLine(failure.Id);
            foreach (var problem in failure.Problems)
                report.AppendLine($"         {problem.ReplaceLineEndings(" ")}");
        }
    }

    /// <summary>
    /// The counts of the ELM checks of a confidential corpus: no library names, definition names or literals.
    /// </summary>
    private static string BuildElmCounts(CensusCorpus corpus, int checkedLibraries, int failedLibraries, int failedLibrariesWithErrors, SignatureCounts signatures, ReferenceComparison? comparison)
    {
        var file = new StringBuilder();
        file.AppendLine($"# ELM check counts for {corpus.RelativeDirectory}; only counts, because the corpus is licensed content.");
        file.AppendLine(CultureInfo.InvariantCulture, $"checkedClean={checkedLibraries}");
        file.AppendLine(CultureInfo.InvariantCulture, $"checkFailuresClean={failedLibraries}");
        file.AppendLine(CultureInfo.InvariantCulture, $"checkFailuresWithErrors={failedLibrariesWithErrors}");
        file.AppendLine(CultureInfo.InvariantCulture, $"signaturesChecked={signatures.Checked}");
        file.AppendLine(CultureInfo.InvariantCulture, $"signaturesSkippedWithoutSignature={signatures.SkippedWithoutSignature}");
        file.AppendLine(CultureInfo.InvariantCulture, $"signaturesSkippedOutsideCorpus={signatures.SkippedOutsideCorpus}");
        if (comparison is null)
            return file.ToString();
        file.AppendLine(CultureInfo.InvariantCulture, $"compared={comparison.Divergences.Count}");
        file.AppendLine(CultureInfo.InvariantCulture, $"identical={comparison.IdenticalLibraries}");
        file.AppendLine(CultureInfo.InvariantCulture, $"noReference={comparison.NoReference.Count}");
        file.AppendLine(CultureInfo.InvariantCulture, $"notCompared={comparison.NotCompared}");
        file.AppendLine(CultureInfo.InvariantCulture, $"comparisonErrors={comparison.ComparisonErrors.Count}");
        file.AppendLine(CultureInfo.InvariantCulture, $"referenceFileProblems={comparison.ReferenceFileProblems.Count}");
        foreach (var kind in Enum.GetValues<DivergenceKind>())
            file.AppendLine(CultureInfo.InvariantCulture, $"{kind}={comparison.Total(kind)}");
        foreach (var difference in KnownDifferences.All)
        {
            var (actualTotal, referenceTotal) = comparison.TotalRewrites(difference.Name);
            file.AppendLine(CultureInfo.InvariantCulture, $"rewritten{difference.Name}Actual={actualTotal}");
            file.AppendLine(CultureInfo.InvariantCulture, $"rewritten{difference.Name}Reference={referenceTotal}");
        }
        return file.ToString();
    }

    #endregion

    #region Compilation

    /// <summary>
    /// The outcome of compiling one clean library to C# and an assembly.
    /// </summary>
    public enum CompileOutcome
    {
        /// <summary>The library compiled to an assembly.</summary>
        Compiled,

        /// <summary>A library it includes, directly or indirectly, did not translate cleanly, so it was not compiled.</summary>
        Blocked,

        /// <summary>The library itself failed to compile: in the ELM preprocessor, the code builder, C# generation or the C# compiler.</summary>
        Failed,

        /// <summary>A library it includes, directly or indirectly, was compiled with it and failed.</summary>
        Cascade,
    }

    /// <summary>
    /// The compile result of one clean library.
    /// </summary>
    /// <param name="Id">The library identifier, as in <see cref="LibraryResult.Id"/>.</param>
    /// <param name="Outcome">Whether it compiled, and if not, why.</param>
    /// <param name="Detail">For a library that did not compile, the dependency or the failure responsible.</param>
    internal sealed record CompileResult(string Id, CompileOutcome Outcome, string? Detail = null);

    /// <summary>
    /// The number of clean libraries per compile outcome.
    /// </summary>
    private readonly record struct CompileCounts(int Compiled, int Blocked, int Failed, int Cascade)
    {
        public static CompileCounts Of(IReadOnlyList<CompileResult> results) =>
            new(results.Count(r => r.Outcome == CompileOutcome.Compiled),
                results.Count(r => r.Outcome == CompileOutcome.Blocked),
                results.Count(r => r.Outcome == CompileOutcome.Failed),
                results.Count(r => r.Outcome == CompileOutcome.Cascade));

        public override string ToString() => $"compiled {Compiled}, blocked {Blocked}, failed {Failed}, cascade {Cascade}";
    }

    /// <summary>
    /// The compile stage of one corpus.
    /// </summary>
    /// <param name="Results">One result per clean library.</param>
    /// <param name="Counts">The number of results per outcome.</param>
    /// <param name="CandidatePath">Where the candidate compile baseline was written.</param>
    /// <param name="ReportPath">Where the compile report was written.</param>
    private sealed record CompileSummary(IReadOnlyList<CompileResult> Results, CompileCounts Counts, string CandidatePath, string ReportPath);

    /// <summary>
    /// Compiles the clean libraries of a corpus, writes the compile report and the candidate compile baseline, and
    /// attaches them unless the corpus is confidential.
    /// </summary>
    private CompileSummary CompileCorpus(CensusCorpus corpus, IReadOnlyList<LibraryResult> results, string outputDirectory)
    {
        var stopwatch = Stopwatch.StartNew();
        var compileResults = Compile(results);
        stopwatch.Stop();
        var counts = CompileCounts.Of(compileResults);

        var reportPath = Path.Combine(outputDirectory, $"{corpus.Name}.compile-report.txt");
        File.WriteAllText(reportPath, BuildCompileReport(corpus, compileResults, counts, stopwatch.Elapsed));
        var candidatePath = Path.Combine(outputDirectory, corpus.CompileBaselineFileName);
        File.WriteAllText(candidatePath, BuildKnownCompileFile(corpus, compileResults));
        if (!corpus.Confidential)
        {
            TestContext.AddResultFile(reportPath);
            TestContext.AddResultFile(candidatePath);
        }

        TestContext.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{corpus.Name}: {counts} in {stopwatch.Elapsed.TotalSeconds:F1}s"));
        TestContext.WriteLine($"Compile report: {reportPath}");
        TestContext.WriteLine($"Candidate compile baseline: {candidatePath}");
        return new CompileSummary(compileResults, counts, candidatePath, reportPath);
    }

    /// <summary>
    /// Compiles the ELM of every clean library to C# and an assembly, as the Java leg compiles the reference ELM.
    /// The ELM compiled is the JSON read back, which the ELM checks validated: what a consumer of the JSON gets.
    /// Returns one result per clean library.
    /// </summary>
    /// <remarks>
    /// A library is compiled together with the libraries it includes, so a library whose includes did not all
    /// translate cleanly is <see cref="CompileOutcome.Blocked"/> and is not compiled at all. Of the libraries compiled,
    /// one without an assembly has <see cref="CompileOutcome.Failed"/> itself, or, when a library it includes has no
    /// assembly either, is a <see cref="CompileOutcome.Cascade"/>.
    /// </remarks>
    private static IReadOnlyList<CompileResult> Compile(IReadOnlyList<LibraryResult> results)
    {
        var compileResults = new Dictionary<string, CompileResult>(StringComparer.Ordinal);
        var libraries = new Dictionary<string, Library>(StringComparer.Ordinal);
        foreach (var result in results.Where(r => r.Outcome == Outcome.Clean))
        {
            if (result.ElmJson is null)
            {
                compileResults[result.Id] = new CompileResult(result.Id, CompileOutcome.Failed, $"the ELM could not be written: {result.ElmWriteError}");
                continue;
            }

            try
            {
                libraries[result.Id] = Library.ParseFromJson(result.ElmJson);
            }
            catch (Exception e)
            {
                compileResults[result.Id] = new CompileResult(result.Id, CompileOutcome.Failed, $"the ELM could not be read: {e.GetType().Name}: {e.Message}");
            }
        }

        var includes = libraries.ToDictionary(
            entry => entry.Key,
            entry => (entry.Value.includes ?? []).Select(include => include.VersionedLibraryIdentifier.ToString()).ToArray(),
            StringComparer.Ordinal);

        // A library is blocked when any library it includes, directly or indirectly, cannot be compiled with it: one
        // that did not translate cleanly, or whose ELM could not be written or read back. The blocking library named
        // is that one, not a library in between that is itself blocked.
        var blockedBy = new Dictionary<string, string?>(StringComparer.Ordinal);
        string? BlockingInclude(string id, HashSet<string> visiting)
        {
            if (blockedBy.TryGetValue(id, out var known))
                return known;
            if (!visiting.Add(id))
                return null;
            string? blocking = null;
            foreach (var include in includes[id])
            {
                blocking = libraries.ContainsKey(include) ? BlockingInclude(include, visiting) : include;
                if (blocking is not null)
                    break;
            }

            visiting.Remove(id);
            blockedBy[id] = blocking;
            return blocking;
        }

        var toCompile = new List<(string Id, Library Library)>();
        foreach (var (id, library) in libraries)
        {
            if (BlockingInclude(id, []) is not { } blocking)
                toCompile.Add((id, library));
            else if (compileResults.ContainsKey(blocking))
                compileResults[id] = new CompileResult(id, CompileOutcome.Blocked, $"includes {blocking}, whose ELM could not be written or read back");
            else
                compileResults[id] = new CompileResult(id, CompileOutcome.Blocked, $"includes {blocking}, which did not translate cleanly");
        }

        var loggerFactory = new FailureCollectingLoggerFactory();
        var toolkit = new ElmToolkit(loggerFactory, new ElmToolkitConfig(AllowInvalidCSharp: false), BatchProcessExceptionContinuation.Continue)
                      .AddElmLibraries(toCompile.Select(c => c.Library))
                      .CompileToAssemblies();
        var compiled = toolkit.GetElmToAssemblyResults().Select(r => r.libraryIdentifier.ToString()).ToHashSet(StringComparer.Ordinal);

        // A library compiled with a library it includes that has no assembly fails because of that library. The one
        // named is the deepest such library, which failed itself, not a library in between that is itself a cascade.
        string? FailedInclude(string id, HashSet<string> visited)
        {
            foreach (var include in includes[id])
            {
                if (!visited.Add(include))
                    continue;
                if (includes.ContainsKey(include) && FailedInclude(include, visited) is { } deeper)
                    return deeper;
                if (!compiled.Contains(include))
                    return include;
            }

            return null;
        }

        foreach (var (id, _) in toCompile)
        {
            if (compiled.Contains(id))
                compileResults[id] = new CompileResult(id, CompileOutcome.Compiled);
            else if (FailedInclude(id, []) is { } failedInclude)
                compileResults[id] = new CompileResult(id, CompileOutcome.Cascade, $"includes {failedInclude}, which failed to compile");
            else
                compileResults[id] = new CompileResult(id, CompileOutcome.Failed, loggerFactory.FailureOf(id) ?? "no assembly, and no failure was logged");
        }

        return compileResults.Values.OrderBy(r => r.Id, StringComparer.Ordinal).ToList();
    }

    /// <summary>
    /// Collects the failures the <see cref="ElmToolkit"/> logs, by the library they name. With
    /// <see cref="BatchProcessExceptionContinuation.Continue"/> it logs a failing library as a warning with the
    /// exception, and names the library in a <c>lib</c> or <c>id</c> argument.
    /// </summary>
    private sealed class FailureCollectingLoggerFactory : ILoggerFactory, ILogger
    {
        private readonly Dictionary<string, string> _failures = new(StringComparer.Ordinal);

        /// <summary>
        /// The first failure logged for the library: the log message, then the innermost exception's type and the first
        /// line of its message, followed by the line after it when the first ends in a colon, as a list of C# compiler
        /// errors does.
        /// </summary>
        public string? FailureOf(string id)
        {
            lock (_failures)
                return _failures.GetValueOrDefault(id);
        }

        public ILogger CreateLogger(string categoryName) => this;

        public void AddProvider(ILoggerProvider provider)
        {
        }

        public void Dispose()
        {
        }

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => logLevel >= LogLevel.Warning;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (exception is null || state is not IReadOnlyList<KeyValuePair<string, object?>> arguments)
                return;
            var library = arguments.FirstOrDefault(a => a.Key is "lib" or "id").Value?.ToString();
            if (library is null)
                return;

            // Wrappers such as "Exception occurred during expression building" carry the cause as their inner exception.
            while (exception.InnerException is { } inner)
                exception = inner;
            var lines = exception.Message.ReplaceLineEndings("\n").Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            var message = lines.Length switch
            {
                0 => "",
                > 1 when lines[0].EndsWith(':') => $"{lines[0]} {lines[1]}",
                _ => lines[0],
            };
            lock (_failures)
                _failures.TryAdd(library, $"{formatter(state, null)}: {exception.GetType().Name}: {message}");
        }
    }

    /// <summary>
    /// Fails when a listed library no longer compiles or is no longer clean; reports compiled libraries that are not
    /// listed as warnings.
    /// </summary>
    private void CompareKnownCompile(CensusCorpus corpus, IReadOnlyList<CompileResult> results, string baselinePath, string reportPath) =>
        Report(KnownCompileCheck(corpus, results, ReadBaselineLines(baselinePath), reportPath));

    /// <summary>
    /// Compares the compile results with the libraries listed in the known-compile file. For a confidential corpus no
    /// warning or failure names a library: they give counts and point to <paramref name="reportPath"/>.
    /// </summary>
    internal static BaselineCheck KnownCompileCheck(CensusCorpus corpus, IReadOnlyList<CompileResult> results, IEnumerable<string> baseline, string reportPath)
    {
        var expected = new HashSet<string>(baseline, StringComparer.Ordinal);
        var byId = results.ToDictionary(r => r.Id, StringComparer.Ordinal);

        var lost = expected.Where(id => !byId.ContainsKey(id)).OrderBy(id => id, StringComparer.Ordinal).ToList();
        var regressed = expected.Where(byId.ContainsKey).Select(id => byId[id]).Where(r => r.Outcome != CompileOutcome.Compiled).OrderBy(r => r.Id, StringComparer.Ordinal).ToList();
        var promoted = results.Where(r => r.Outcome == CompileOutcome.Compiled && !expected.Contains(r.Id)).ToList();
        IReadOnlyList<string> warnings = corpus.Confidential
            ? promoted.Count > 0 ? [$"WARNING: {promoted.Count} libraries now compile but are not listed in {corpus.CompileBaselineFileName}; copy the candidate into {corpus.BaselineLocation}."] : []
            : promoted.Select(r => $"WARNING: {r.Id} now compiles but is not listed in {corpus.CompileBaselineFileName}; add it.").ToList();

        if (lost.Count == 0 && regressed.Count == 0)
            return new(warnings, null);

        var lines = regressed.Select(r => $"{r.Id}: {r.Outcome}: {r.Detail}")
                             .Concat(lost.Select(id => $"{id}: no longer translates cleanly"))
                             .ToList();
        return new(warnings, $"{corpus.Name}: libraries listed in {corpus.CompileBaselineFileName} no longer compile."
                             + Details(corpus, lines, "libraries") + (corpus.Confidential ? $" See {reportPath}." : ""));
    }

    private static string BuildCompileReport(CensusCorpus corpus, IReadOnlyList<CompileResult> results, CompileCounts counts, TimeSpan elapsed)
    {
        var report = new StringBuilder();
        report.AppendLine($"# Compile census: {corpus.Name}");
        report.AppendLine($"Directory: {corpus.RelativeDirectory}");
        report.AppendLine($"Clean libraries: {results.Count}");
        report.AppendLine($"Summary: {counts}");
        report.AppendLine(CultureInfo.InvariantCulture, $"Elapsed: {elapsed.TotalSeconds:F1}s");
        report.AppendLine();

        report.AppendLine("## Histogram of failures (libraries, normalized failure)");
        var histogram = results
                        .Where(r => r.Outcome == CompileOutcome.Failed)
                        .GroupBy(r => Normalize(r.Detail ?? ""), StringComparer.Ordinal)
                        .Select(g => (Failure: g.Key, Libraries: g.Count()))
                        .OrderByDescending(x => x.Libraries)
                        .ThenBy(x => x.Failure, StringComparer.Ordinal);
        foreach (var (failure, libraries) in histogram)
            report.AppendLine(CultureInfo.InvariantCulture, $"{libraries,5}  {failure}");
        report.AppendLine();

        report.AppendLine("## Libraries");
        foreach (var r in results)
        {
            report.AppendLine($"{r.Outcome,-8} {r.Id}");
            if (r.Detail is { } detail)
                report.AppendLine($"         {detail.ReplaceLineEndings(" ")}");
        }

        return report.ToString();
    }

    private static string BuildKnownCompileFile(CensusCorpus corpus, IReadOnlyList<CompileResult> results)
    {
        var file = new StringBuilder();
        file.AppendLine($"# Libraries in {corpus.RelativeDirectory} whose .NET-translated ELM compiles to an assembly");
        if (corpus.Models.Length > 0)
            file.AppendLine($"# with models {string.Join(", ", corpus.Models)}.");
        file.AppendLine("# Checked by TranslatorCensusTest: a listed library that no longer compiles fails the test.");
        file.AppendLine("# Refresh by copying the candidate file the test writes next to its report over this one; see README.md.");
        foreach (var id in results.Where(r => r.Outcome == CompileOutcome.Compiled).Select(r => r.Id))
            file.AppendLine(id);
        return file.ToString();
    }

    /// <summary>
    /// The number of libraries per outcome.
    /// </summary>
    private readonly record struct CensusCounts(int Total, int Clean, int Errors, int Crash)
    {
        public static CensusCounts Of(IReadOnlyList<LibraryResult> results) =>
            new(results.Count,
                results.Count(r => r.Outcome == Outcome.Clean),
                results.Count(r => r.Outcome == Outcome.Errors),
                results.Count(r => r.Outcome == Outcome.Crash));

        public override string ToString() => $"total {Total}, clean {Clean}, errors {Errors}, crash {Crash}";
    }

    private static readonly Regex DoubleQuoted = new("\"[^\"]*\"", RegexOptions.Compiled);
    private static readonly Regex SingleQuoted = new("'[^']*'", RegexOptions.Compiled);
    private static readonly Regex Digits = new(@"\b[0-9]+\b", RegexOptions.Compiled);

    /// <summary>
    /// Replaces quoted strings and stand-alone digit runs, so messages that differ only in identifiers
    /// or positions group together. Digits inside a word (<c>hl7</c>, <c>net8</c>) are kept.
    /// </summary>
    private static string Normalize(string message)
    {
        var normalized = DoubleQuoted.Replace(message, "\"…\"");
        normalized = SingleQuoted.Replace(normalized, "'…'");
        normalized = Digits.Replace(normalized, "N");
        return normalized.ReplaceLineEndings(" ");
    }

    private static string BuildReport(CensusCorpus corpus, int cqlFileCount, IReadOnlyList<LibraryResult> results, CensusCounts counts, TimeSpan elapsed)
    {
        var report = new StringBuilder();
        report.AppendLine($"# Translator census: {corpus.Name}");
        report.AppendLine($"Directory: {corpus.RelativeDirectory}");
        report.AppendLine($"Additional models: {(corpus.Models.Length == 0 ? "(none)" : string.Join(", ", corpus.Models))}");
        report.AppendLine($"Framework: {RuntimeInformationDescription}");
        report.AppendLine($"CQL files: {cqlFileCount}");
        report.AppendLine($"Summary: {counts}");
        report.AppendLine(CultureInfo.InvariantCulture, $"Elapsed: {elapsed.TotalSeconds:F1}s");
        var unspecified = results.Sum(r => r.UnspecifiedSeverityCount);
        if (unspecified > 0)
            report.AppendLine($"Annotations without a specified severity (counted as info): {unspecified}");
        report.AppendLine();

        report.AppendLine("## Histogram (libraries, occurrences, normalized message)");
        var histogram = results
                        .SelectMany(r => r.HistogramMessages.Select(message => (r.Id, Message: message)))
                        .GroupBy(x => x.Message, StringComparer.Ordinal)
                        .Select(g => (Message: g.Key, Libraries: g.Select(x => x.Id).Distinct(StringComparer.Ordinal).Count(), Occurrences: g.Count()))
                        .OrderByDescending(x => x.Libraries)
                        .ThenByDescending(x => x.Occurrences)
                        .ThenBy(x => x.Message, StringComparer.Ordinal);
        foreach (var (message, libraries, occurrences) in histogram)
            report.AppendLine(CultureInfo.InvariantCulture, $"{libraries,5} {occurrences,6}  {message}");
        report.AppendLine();

        report.AppendLine("## Libraries");
        foreach (var r in results)
        {
            report.AppendLine($"{r.Outcome,-6} {r.Id}");
            foreach (var line in r.ReportLines)
                report.AppendLine($"         {line}");
        }

        return report.ToString();
    }

    private static string RuntimeInformationDescription => System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription;

    private static string BuildKnownPassFile(CensusCorpus corpus, IReadOnlyList<LibraryResult> results)
    {
        var file = new StringBuilder();
        file.AppendLine($"# Libraries in {corpus.RelativeDirectory} that the .NET translator translates without errors");
        if (corpus.Models.Length > 0)
            file.AppendLine($"# with models {string.Join(", ", corpus.Models)}.");
        file.AppendLine("# Checked by TranslatorCensusTest: a listed library that no longer translates cleanly fails the test.");
        file.AppendLine("# Refresh by copying the candidate file the test writes next to its report over this one; see README.md.");
        foreach (var id in results.Where(r => r.Outcome == Outcome.Clean).Select(r => r.Id).OrderBy(id => id, StringComparer.Ordinal))
            file.AppendLine(id);
        return file.ToString();
    }

    #endregion
}
