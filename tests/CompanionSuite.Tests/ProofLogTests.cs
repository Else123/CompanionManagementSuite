using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CompanionSuite.Diagnostics;
using Xunit;

namespace CompanionSuite.Tests
{
    public class ProofFormatTests
    {
        [Fact]
        public void Decision_HasTagWhoDecisionInputsAndBeforeAfter()
        {
            string line = ProofFormat.Decision("equip", "Lyn", "archetype=Bow", "swap helmet", "Old Cap", "Steel Helm");
            Assert.Equal("equip Lyn: swap helmet [archetype=Bow] (Old Cap -> Steel Helm)", line);
        }

        [Fact]
        public void Decision_LeavesOutEmptyParts()
        {
            Assert.Equal("governor Lyn: appointed", ProofFormat.Decision("governor", "Lyn", null, "appointed", null, null));
            Assert.Equal("shop Lyn: bought (0 -> 1)", ProofFormat.Decision("shop", "Lyn", "", "bought", "0", "1"));
        }

        [Fact]
        public void Skip_Format()
        {
            Assert.Equal("skip equip Lyn: not Auto", ProofFormat.Skip("equip", "Lyn", "not Auto"));
        }

        [Fact]
        public void UiLines_Format()
        {
            Assert.Equal("UI click: Clan panel btn_allowance", ProofFormat.UiClick("Clan panel", "btn_allowance"));
            Assert.Equal("UI window: Muster opened", ProofFormat.UiWindow("Muster", true));
            Assert.Equal("UI window: Muster closed", ProofFormat.UiWindow("Muster", false));
            Assert.Equal("UI result: Muster Apply: 3 troops moved", ProofFormat.UiResult("Muster", "Apply", "3 troops moved"));
        }

        [Fact]
        public void Summary_Format()
        {
            Assert.Equal("summary daily equip: changed=2 skipped=5 failed=0", ProofFormat.Summary("daily", "equip", 2, 5, 0));
        }

        [Fact]
        public void SessionHeader_HasVersionCommitModulesAndNoPath()
        {
            List<string> header = ProofFormat.SessionHeader(
                "0.6.0", "abc1234", "2026-12-15 10:00:00", "companion-suite.log", new[] { "Native", "SandBox", "CompanionManagementSuite" });
            string text = string.Join("\n", header);
            Assert.Contains("Module version : 0.6.0", text);
            Assert.Contains("Build commit   : abc1234", text);
            Assert.Contains("Log file       : companion-suite.log", text);
            Assert.Contains("Modules (3, load order): Native, SandBox, CompanionManagementSuite", text);
            Assert.DoesNotContain(Path.DirectorySeparatorChar.ToString(), text);
        }

        [Fact]
        public void SessionHeader_MissingCommitAndModules_SaysUnknown()
        {
            string text = string.Join("\n", ProofFormat.SessionHeader("v", null, "t", "f.log", new string[0]));
            Assert.Contains("Build commit   : unknown", text);
            Assert.Contains("(unavailable)", text);
        }

        [Fact]
        public void SettingsBlock_ListsAllNameValuePairs()
        {
            List<string> block = ProofFormat.SettingsBlock(new[]
            {
                new KeyValuePair<string, string>("AllowanceCap", "30000"),
                new KeyValuePair<string, string>("DebugTrace", "False"),
            });
            Assert.Equal(new[] { "MCM settings at session start (2):", "  AllowanceCap=30000", "  DebugTrace=False" }, block);
        }

        [Fact]
        public void ValueText_IsCultureInvariant()
        {
            var previous = System.Globalization.CultureInfo.CurrentCulture;
            try
            {
                System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo("de-DE");
                Assert.Equal("0.4", ProofFormat.ValueText(0.4));
                Assert.Equal("True", ProofFormat.ValueText(true));
                Assert.Equal("(null)", ProofFormat.ValueText(null));
            }
            finally
            {
                System.Globalization.CultureInfo.CurrentCulture = previous;
            }
        }
    }

    public class SkipDedupeTests
    {
        [Fact]
        public void SameReasonRepeated_LogsOnce_AcrossAnyNumberOfDays()
        {
            var dedupe = new SkipDedupe();
            Assert.True(dedupe.ShouldLog("equip", "Lyn", "not Auto"));
            for (int day = 0; day < 5; day++)
            {
                Assert.False(dedupe.ShouldLog("equip", "Lyn", "not Auto"));
            }
        }

        [Fact]
        public void NewReason_LogsAgain_AndBackToTheOldReasonToo()
        {
            var dedupe = new SkipDedupe();
            Assert.True(dedupe.ShouldLog("equip", "Lyn", "not Auto"));
            Assert.True(dedupe.ShouldLog("equip", "Lyn", "not in party"));
            Assert.False(dedupe.ShouldLog("equip", "Lyn", "not in party"));
            Assert.True(dedupe.ShouldLog("equip", "Lyn", "not Auto"));
        }

        [Fact]
        public void DifferentFeatureOrHero_AreIndependent()
        {
            var dedupe = new SkipDedupe();
            Assert.True(dedupe.ShouldLog("equip", "Lyn", "x"));
            Assert.True(dedupe.ShouldLog("shopping", "Lyn", "x"));
            Assert.True(dedupe.ShouldLog("equip", "Arzagos", "x"));
        }

        [Fact]
        public void Reset_ForgetsEverything()
        {
            var dedupe = new SkipDedupe();
            dedupe.ShouldLog("equip", "Lyn", "x");
            dedupe.Reset();
            Assert.True(dedupe.ShouldLog("equip", "Lyn", "x"));
        }
    }

    public class LogSanitizerTests
    {
        private static readonly string[] Home = { @"C:\Users\Jane Doe\Documents", @"C:\Users\Jane Doe" };

        [Fact]
        public void ProfileAndDocumentsPaths_BecomeTilde_InEitherSlashStyleAndCase()
        {
            Assert.Equal(@"open ~\x.txt failed", LogSanitizer.Clean(@"open C:\Users\Jane Doe\Documents\x.txt failed", Home));
            Assert.Equal("~/a", LogSanitizer.Clean("c:/users/jane doe/a", Home));
            Assert.Equal("~", LogSanitizer.Clean(@"C:\Users\Jane Doe\Documents", Home));
        }

        [Fact]
        public void StackFrame_KeepsOnlyTheFileName()
        {
            string frame = @"   at CompanionSuite.Foo.Bar() in C:\build\agent\src\Integration\Foo.cs:line 42";
            Assert.Equal("   at CompanionSuite.Foo.Bar() in Foo.cs:line 42", LogSanitizer.Clean(frame, Home));
        }

        [Fact]
        public void FrameUnderTheProfile_LosesTheProfileToo()
        {
            string frame = @"   at X.Y() in C:\Users\Jane Doe\src\Foo.cs:line 7";
            string cleaned = LogSanitizer.Clean(frame, Home);
            Assert.Equal("   at X.Y() in Foo.cs:line 7", cleaned);
            Assert.DoesNotContain("Jane", cleaned);
        }

        [Fact]
        public void TextWithoutPaths_IsUnchanged_AndNullIsNull()
        {
            Assert.Equal("plain message", LogSanitizer.Clean("plain message", Home));
            Assert.Null(LogSanitizer.Clean(null, Home));
        }
    }

    public class ProofCountersTests
    {
        [Fact]
        public void Flush_OneSortedLinePerFeature_ThenResets()
        {
            var counters = new ProofCounters();
            counters.Count("shopping", ProofOutcome.Skipped);
            counters.Count("equip", ProofOutcome.Changed);
            counters.Count("equip", ProofOutcome.Changed);
            counters.Count("equip", ProofOutcome.Skipped);
            counters.Count("equip", ProofOutcome.Failed);

            List<string> lines = counters.Flush("daily");
            Assert.Equal(new[]
            {
                "summary daily equip: changed=2 skipped=1 failed=1",
                "summary daily shopping: changed=0 skipped=1 failed=0",
            }, lines);

            Assert.Empty(counters.Flush("daily"));
            counters.Count("equip", ProofOutcome.Changed);
            Assert.Equal(new[] { "summary daily equip: changed=1 skipped=0 failed=0" }, counters.Flush("daily"));
        }

        [Fact]
        public void EmptyFeature_IsIgnored()
        {
            var counters = new ProofCounters();
            counters.Count(null, ProofOutcome.Changed);
            counters.Count(string.Empty, ProofOutcome.Changed);
            Assert.Empty(counters.Flush("daily"));
        }
    }

    public class RollingLogFileTests : IDisposable
    {
        private readonly string _dir = Path.Combine(Path.GetTempPath(), "cms-rolltest-" + Guid.NewGuid().ToString("N"));

        public RollingLogFileTests()
        {
            Directory.CreateDirectory(_dir);
        }

        public void Dispose()
        {
            Directory.Delete(_dir, true);
        }

        [Fact]
        public void BelowCap_NoRoll()
        {
            string path = Path.Combine(_dir, "a.log");
            using (var file = new RollingLogFile(path, path + ".prev", 1000))
            {
                file.WriteLine("hello");
                Assert.Equal(0, file.Rolls);
            }

            Assert.False(File.Exists(path + ".prev"));
        }

        [Fact]
        public void AtCap_RollsToPrevious_AndContinues()
        {
            string path = Path.Combine(_dir, "a.log");
            string prev = Path.Combine(_dir, "a.prev");
            using (var file = new RollingLogFile(path, prev, 200))
            {
                for (int i = 0; i < 10; i++)
                {
                    file.WriteLine("line-" + i + "-0123456789012345"); // ~21 bytes + newline each
                }

                Assert.Equal(1, file.Rolls);
                Assert.True(file.BytesWritten <= 200);
            }

            string[] current = File.ReadAllLines(path);
            string[] previous = File.ReadAllLines(prev);
            Assert.Contains("line-9-0123456789012345", current);
            Assert.Contains("line-0-0123456789012345", previous);
            Assert.StartsWith("--- log rolled", current[0]);
            Assert.True(new FileInfo(path).Length <= 200);
            Assert.True(new FileInfo(prev).Length <= 200);
        }

        [Fact]
        public void SecondRoll_ReplacesOlderPrevious()
        {
            string path = Path.Combine(_dir, "a.log");
            string prev = Path.Combine(_dir, "a.prev");
            using (var file = new RollingLogFile(path, prev, 120))
            {
                for (int i = 0; i < 30; i++)
                {
                    file.WriteLine("entry-" + i.ToString("00") + "-0123456789012345");
                }

                Assert.True(file.Rolls >= 2);
            }

            Assert.DoesNotContain("entry-00-0123456789012345", File.ReadAllLines(prev));
            Assert.Single(Directory.GetFiles(_dir, "*.prev"));
        }

        [Fact]
        public void LockedPrevious_WritesTruncatedNote_NotRolledNote_AndStaysBounded()
        {
            string path = Path.Combine(_dir, "a.log");
            string prev = Path.Combine(_dir, "a.prev");
            File.WriteAllText(prev, "old");
            using (var holder = new FileStream(prev, FileMode.Open, FileAccess.Read, FileShare.Read)) // no Delete share
            using (var file = new RollingLogFile(path, prev, 200))
            {
                for (int i = 0; i < 10; i++)
                {
                    file.WriteLine("line-" + i + "-0123456789012345");
                }

                Assert.Equal(1, file.Rolls);
                Assert.True(file.BytesWritten <= 200);
            }

            string[] current = File.ReadAllLines(path);
            Assert.StartsWith("--- log truncated at the size cap (could not move to a.prev)", current[0]);
            Assert.DoesNotContain(current, l => l.Contains("log rolled"));
            Assert.Contains("line-9-0123456789012345", current);
            Assert.Equal("old", File.ReadAllText(prev));
        }

        [Fact]
        public void MultiByteText_IsCountedInUtf8Bytes()
        {
            string path = Path.Combine(_dir, "a.log");
            using (var file = new RollingLogFile(path, path + ".prev", 100000))
            {
                file.WriteLine("\u00e4\u00f6\u00fc \u20ac \U0001F600 plain");
                file.WriteLine("\u00e4\u00f6\u00fc");
                Assert.Equal(new FileInfo(path).Length, file.BytesWritten);
            }
        }
    }

    /// <summary>
    /// Tests of the static SuiteLog facade. One class on purpose: the log is process-global state, and
    /// xUnit runs the tests of one class one after the other.
    /// </summary>
    public class SuiteLogProofTests : IDisposable
    {
        private readonly string _dir = Path.Combine(Path.GetTempPath(), "cms-logtest-" + Guid.NewGuid().ToString("N"));

        public SuiteLogProofTests()
        {
            Directory.CreateDirectory(_dir);
            SuiteLog.Stop();
            SuiteLog.ProofLogging = true;
            SuiteLog.DebugTrace = false;
            SuiteLog.DayProvider = null;
            SuiteLog.StartAt(_dir, SuiteLog.DefaultMaxBytes, "1.0", "abc1234", new[] { "Native", "CompanionManagementSuite" });
        }

        public void Dispose()
        {
            SuiteLog.Stop();
            SuiteLog.ProofLogging = true;
            SuiteLog.DebugTrace = false;
            SuiteLog.DayProvider = null;
            Directory.Delete(_dir, true);
        }

        private List<string> Lines()
        {
            SuiteLog.Stop();
            return File.ReadAllLines(Path.Combine(_dir, "companion-suite.log")).ToList();
        }

        [Fact]
        public void Header_HasCommitAndModules_AndSettingsBlockOnlyOnce()
        {
            SuiteLog.WriteSettingsBlock(new[] { new KeyValuePair<string, string>("AllowanceCap", "30000") });
            SuiteLog.WriteSettingsBlock(new[] { new KeyValuePair<string, string>("AllowanceCap", "1") });
            string text = string.Join("\n", Lines());
            Assert.Contains("Build commit   : abc1234", text);
            Assert.Contains("Modules (2, load order): Native, CompanionManagementSuite", text);
            Assert.Contains("  AllowanceCap=30000", text);
            Assert.DoesNotContain("AllowanceCap=1", text);
        }

        [Fact]
        public void Trace_IsSuppressed_WhenDebugTraceOff_EvenWithProofLoggingOn()
        {
            SuiteLog.ProofLogging = true;
            SuiteLog.DebugTrace = false;
            SuiteLog.Trace("per-candidate table");
            SuiteLog.Line("proof line");
            string text = string.Join("\n", Lines());
            Assert.Contains("proof line", text);
            Assert.DoesNotContain("per-candidate table", text);
        }

        [Fact]
        public void Trace_IsWritten_WhenDebugTraceOn()
        {
            SuiteLog.DebugTrace = true;
            SuiteLog.Trace("per-candidate table");
            Assert.Contains("per-candidate table", string.Join("\n", Lines()));
        }

        [Fact]
        public void ProofLoggingOff_KeepsOnlyHeaderWarningsErrorsAndSummaries()
        {
            SuiteLog.ProofLogging = false;
            SuiteLog.Line("proof line");
            SuiteLog.Detail("detail line");
            SuiteLog.Decision("equip", "Lyn", null, "swap", "a", "b");
            SuiteLog.UiClick("Muster", "Apply");
            SuiteLog.Skip("equip", "Lyn", "not Auto");
            using (PassScope scope = SuiteLog.Pass("A pass", false))
            {
                scope.Complete(true, "pass summary");
            }

            SuiteLog.Warn("a warning");
            SuiteLog.Error("ctx", new InvalidOperationException("boom"));
            SuiteLog.FlushSummaries();
            string text = string.Join("\n", Lines());

            Assert.DoesNotContain("proof line", text);
            Assert.DoesNotContain("detail line", text);
            Assert.DoesNotContain("swap", text);
            Assert.DoesNotContain("UI click", text);
            Assert.DoesNotContain("skip equip", text);
            Assert.DoesNotContain("A pass", text);
            Assert.Contains("WARN  a warning", text);
            Assert.Contains("ERROR ctx: InvalidOperationException - boom", text);
            Assert.Contains("summary daily equip: changed=0 skipped=1 failed=0", text);
            Assert.Contains("Build commit", text);
        }

        [Fact]
        public void AwayHero_OneOwnerOfTheSkipKey_WritesOneLineOverSeveralDays()
        {
            // After the fix only the away pass skips an away hero (the main-party passes leave the hero out).
            for (int day = 0; day < 5; day++)
            {
                SuiteLog.Skip("equip", "Lyn", "auto-equip is Suggest, not Auto");
            }

            SuiteLog.FlushSummaries();
            List<string> lines = Lines();
            Assert.Single(lines, l => l == "skip equip Lyn: auto-equip is Suggest, not Auto");
            Assert.Contains("summary daily equip: changed=0 skipped=5 failed=0", lines);
        }

        [Fact]
        public void TwoWritersWithAlternatingReasons_RepeatTheLineEveryDay()
        {
            // The defect the scope fix removes: two passes sharing one key with different reasons.
            for (int day = 0; day < 3; day++)
            {
                SuiteLog.Skip("equip", "Lyn", "not travelling with the party");
                SuiteLog.Skip("equip", "Lyn", "auto-equip is Suggest, not Auto");
            }

            Assert.Equal(6, Lines().Count(l => l.StartsWith("skip equip Lyn:")));
        }

        [Fact]
        public void MultiRoleHolder_WithRoleInTheKey_WritesEachRoleLineOnce()
        {
            for (int day = 0; day < 4; day++)
            {
                SuiteLog.Skip("party-role", "Lyn Scout", "already held (best scout)");
                SuiteLog.Skip("party-role", "Lyn Surgeon", "already held (best surgeon)");
            }

            List<string> lines = Lines();
            Assert.Single(lines, l => l == "skip party-role Lyn Scout: already held (best scout)");
            Assert.Single(lines, l => l == "skip party-role Lyn Surgeon: already held (best surgeon)");
        }

        [Fact]
        public void Skip_IsWrittenOnReasonChangeOnly_ButAlwaysCounted()
        {
            SuiteLog.Skip("equip", "Lyn", "not Auto");
            SuiteLog.Skip("equip", "Lyn", "not Auto");
            SuiteLog.Skip("equip", "Lyn", "not Auto");
            SuiteLog.Skip("equip", "Lyn", "no party");
            SuiteLog.Skip("equip", "Lyn", "not Auto");
            SuiteLog.Skip("equip", "Arzagos", "no party");
            SuiteLog.FlushSummaries();
            List<string> lines = Lines();

            Assert.Equal(2, lines.Count(l => l == "skip equip Lyn: not Auto"));
            Assert.Single(lines, l => l == "skip equip Lyn: no party");
            Assert.Single(lines, l => l == "skip equip Arzagos: no party");
            Assert.Contains("summary daily equip: changed=0 skipped=6 failed=0", lines);
        }

        [Fact]
        public void DroppedQuietPass_LeavesOneSkipLineInsteadOfSilence_NotOnePerRun()
        {
            RunQuietPass();
            RunQuietPass();
            RunQuietPass();
            List<string> lines = Lines();

            Assert.Equal(1, lines.Count(l => l == "skip Automatic equip pass: nothing to do"));
            Assert.DoesNotContain(lines, l => l.Contains("=== Automatic equip pass ==="));
        }

        [Fact]
        public void DroppedQuietPass_WithOwnSkipLines_AddsNoExtraLine()
        {
            using (PassScope scope = SuiteLog.Pass("Automatic equip pass", true))
            {
                SuiteLog.Skip("equip", "Lyn", "not Auto");
                scope.Complete(false, "nothing to do");
            }

            List<string> lines = Lines();
            Assert.Contains("skip equip Lyn: not Auto", lines);
            Assert.DoesNotContain(lines, l => l.StartsWith("skip Automatic"));
        }

        [Fact]
        public void ChangedQuietPass_IsWrittenWithItsLines()
        {
            using (PassScope scope = SuiteLog.Pass("Automatic equip pass", true))
            {
                SuiteLog.Decision("equip", "Lyn", null, "swap helmet", "Old Cap", "Steel Helm");
                scope.Complete(true, "1 slot");
            }

            string text = string.Join("\n", Lines());
            Assert.Contains("=== Automatic equip pass ===", text);
            Assert.Contains("equip Lyn: swap helmet (Old Cap -> Steel Helm)", text);
        }

        [Fact]
        public void Summaries_FlushOncePerFeature_ResetAndAreWrittenAtSessionEnd()
        {
            SuiteLog.Count("equip", ProofOutcome.Changed);
            SuiteLog.Count("equip", ProofOutcome.Changed);
            SuiteLog.Count("shopping", ProofOutcome.Failed);
            SuiteLog.FlushSummaries();
            SuiteLog.FlushSummaries(); // nothing counted since: no repeat
            SuiteLog.Count("equip", ProofOutcome.Skipped);
            List<string> lines = Lines(); // Stop() flushes the rest as the session summary

            Assert.Single(lines, l => l == "summary daily equip: changed=2 skipped=0 failed=0");
            Assert.Single(lines, l => l == "summary daily shopping: changed=0 skipped=0 failed=1");
            Assert.Single(lines, l => l == "summary session equip: changed=0 skipped=1 failed=0");
        }

        [Fact]
        public void UiEvents_AreWrittenAsProofLines()
        {
            SuiteLog.UiClick("Clan panel", "btn_allowance");
            SuiteLog.UiWindow("Muster", true);
            SuiteLog.UiResult("Muster", "Apply", "3 moved");
            List<string> lines = Lines();
            Assert.Contains("UI click: Clan panel btn_allowance", lines);
            Assert.Contains("UI window: Muster opened", lines);
            Assert.Contains("UI result: Muster Apply: 3 moved", lines);
        }

        [Fact]
        public void LogFile_HoldsNoDirectoryPath()
        {
            string text = string.Join("\n", Lines());
            Assert.DoesNotContain(_dir, text);
        }

        [Fact]
        public void Error_HoldsNoProfileOrDocumentsPath_AndOnlyFileNamesInFrames()
        {
            string profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            string documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            Exception thrown;
            try
            {
                throw new IOException("cannot open " + Path.Combine(documents, "Mount and Blade", "x.txt") + " for " + profile);
            }
            catch (Exception ex)
            {
                thrown = ex;
            }

            SuiteLog.Error("ctx " + Path.Combine(profile, "a"), thrown);
            string text = string.Join("\n", Lines());

            Assert.Contains("ERROR ctx ~", text);
            Assert.Contains("cannot open ~", text);
            Assert.DoesNotContain(profile, text);
            Assert.DoesNotContain(documents, text);
            Assert.DoesNotContain(_dir, text);
            Assert.DoesNotMatch(@" in [A-Za-z]:\\", text);
        }

        private static void RunQuietPass()
        {
            using (PassScope scope = SuiteLog.Pass("Automatic equip pass", true))
            {
                SuiteLog.Line("detail that is held back");
                scope.Complete(false, "nothing to do");
            }
        }
    }
}
