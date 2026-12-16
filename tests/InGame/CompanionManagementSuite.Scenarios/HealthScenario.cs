using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using CompanionSuite.Diagnostics;
using CompanionSuite.Integration;
using CompanionSuite.Persistence;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TestRig.Harness.Logic;

namespace CompanionManagementSuite.Scenarios
{
    /// <summary>
    /// Health check: every campaign behavior and GameModel that CompanionSuiteSubModule registers
    /// is live in a running campaign. Game time stays stopped, there are no Days steps.
    /// </summary>
    public sealed class HealthScenario : IScenario
    {
        private const string ErrorMarker = "ERROR ";

        // State from the first (pre-soak) call, kept for the second one on the same instance.
        private bool _baselineTaken;
        private string _logPath;
        private long _baselineLength;

        public string Id => "companionsuite.health";

        public IEnumerable<ScenarioStep> Run(IScenarioContext ctx)
        {
            CheckBehavior<CompanionSuiteBehavior>(ctx);
            CheckBehavior<AutoBuildBehavior>(ctx);

            // The mod's model derives from DefaultEquipmentSelectionModel and does not wrap a
            // previously registered model, so it replaces the slot. Another mod may legitimately
            // chain on top of it, so the check is "is" (type or subclass), not exact type equality.
            // A model from a mod that replaces the slot without chaining still fails it, which is
            // exactly the conflict this check should expose.
            EquipmentSelectionModel active = Campaign.Current.Models.EquipmentSelectionModel;
            string activeName = active == null ? "null" : active.GetType().FullName;
            ctx.Check("model.equipment-selection", active is RoleAwareEquipmentSelectionModel,
                "Models.EquipmentSelectionModel is " + typeof(RoleAwareEquipmentSelectionModel).FullName,
                activeName);

            // The harness calls a health scenario twice on this instance: before the soak and after
            // it. The first call is told apart by the missing baseline, not by Day == 0.
            if (!_baselineTaken)
            {
                TakeLogBaseline(ctx);
            }
            else
            {
                CheckLogSinceBaseline(ctx);
            }

            yield break;
        }

        private void TakeLogBaseline(IScenarioContext ctx)
        {
            _logPath = SuiteLog.LogPath;
            _baselineLength = GetLength(_logPath);
            _baselineTaken = true;
            ctx.Log("mod log baseline: " + (_logPath ?? "(log not open)") + " at " + _baselineLength + " bytes (day " + ctx.Day + ")");
        }

        private void CheckLogSinceBaseline(IScenarioContext ctx)
        {
            if (_logPath == null || !File.Exists(_logPath))
            {
                ctx.Log("mod log check skipped: no mod log file (path " + (_logPath ?? "unknown") + ")");
                return;
            }

            string appended;
            try
            {
                appended = ReadFrom(_logPath, _baselineLength);
            }
            catch (IOException ex)
            {
                ctx.Check("log.no-errors", false, "mod log readable", ex.Message);
                return;
            }

            // SuiteLog.Error writes "ERROR <context>: ..." (after the section indent); Warn writes
            // "WARN  ..." and is deliberately not counted. A stack trace line never starts with "ERROR ".
            var errors = new List<string>();
            foreach (string line in appended.Split('\n'))
            {
                if (line.TrimStart().StartsWith(ErrorMarker, StringComparison.Ordinal))
                {
                    errors.Add(line.Trim());
                }
            }

            ctx.Check("log.no-errors", errors.Count == 0,
                "no '" + ErrorMarker.Trim() + "' lines in the " + appended.Length + " chars appended since day-0 baseline",
                errors.Count == 0 ? "none" : errors.Count + ", first: " + errors[0]);

            CheckSessionStart(ctx);
        }

        /// <summary>
        /// S1: since this session was loaded, the session-start round ran exactly once and wrote its proof
        /// line and its chat decision line (also written when the clan has no companion). Reads the whole
        /// log from the last "Game initialization finished" section, because the round runs on the first
        /// map tick, before the day-0 baseline.
        /// </summary>
        private void CheckSessionStart(IScenarioContext ctx)
        {
            if (!SuiteLog.ProofLogging || _logPath == null || !File.Exists(_logPath))
            {
                ctx.Log("session-start check skipped: " + (!SuiteLog.ProofLogging
                    ? "proof logging (VerboseLog) is off, the proof lines are not written"
                    : "no mod log file (path " + (_logPath ?? "unknown") + ")"));
                return;
            }

            string whole;
            try
            {
                whole = ReadFrom(_logPath, 0);
            }
            catch (IOException ex)
            {
                ctx.Check("session-start.log-readable", false, "mod log readable", ex.Message);
                return;
            }

            int from = whole.LastIndexOf("=== Game initialization finished ===", StringComparison.Ordinal);
            string[] lines = (from >= 0 ? whole.Substring(from) : whole).Split('\n');
            int rounds = lines.Count(l => l.Contains("session-start round:"));
            int chats = lines.Count(l => l.Contains("session-chat clan:"));
            int sections = lines.Count(l => l.Contains("=== Session start ==="));
            ctx.Check("session-start.round-once", rounds == 1 && sections == 1,
                "exactly 1 'session-start round:' line and 1 Session start section since the load",
                rounds + " line(s), " + sections + " section(s)");
            ctx.Check("session-start.chat-decision-once", chats == 1,
                "exactly 1 'session-chat clan:' line since the load", chats.ToString());
        }

        private static long GetLength(string path)
        {
            return path != null && File.Exists(path) ? new FileInfo(path).Length : 0;
        }

        /// <summary>Reads only the bytes appended after <paramref name="offset"/>; the game keeps writing, hence ReadWrite sharing.</summary>
        private static string ReadFrom(string path, long offset)
        {
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                // A shorter file than the baseline means the log was recreated; read it all.
                stream.Seek(offset <= stream.Length ? offset : 0, SeekOrigin.Begin);
                using (var reader = new StreamReader(stream, Encoding.UTF8))
                {
                    return reader.ReadToEnd();
                }
            }
        }

        private static void CheckBehavior<T>(IScenarioContext ctx) where T : class, ICampaignBehavior
        {
            T behavior = Campaign.Current.GetCampaignBehavior<T>();
            ctx.Check("behavior." + typeof(T).Name, behavior != null,
                typeof(T).FullName + " registered", behavior != null ? "ok" : "null");
        }
    }
}
