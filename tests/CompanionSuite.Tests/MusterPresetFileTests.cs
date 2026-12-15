using System.Collections.Generic;
using CompanionSuite.Muster;
using Xunit;

namespace CompanionSuite.Tests
{
    public class MusterPresetFileTests
    {
        private static MusterPreset Preset(string name, string culture, params object[] pairs)
        {
            var list = new List<KeyValuePair<string, int>>();
            for (int i = 0; i < pairs.Length; i += 2)
            {
                list.Add(new KeyValuePair<string, int>((string)pairs[i], (int)pairs[i + 1]));
            }
            return new MusterPreset(name, new MusterPlan(culture, list));
        }

        [Fact]
        public void Upsert_IntoEmptyText_WritesHeaderAndLine()
        {
            string text = MusterPresetFile.Upsert(null, Preset("A", "empire", "t1", 3));

            Assert.Equal(MusterPresetFormat.HeaderLine + "\nA|empire|t1=3\n", text);
        }

        [Fact]
        public void Upsert_KeepsTroopsOfAbsentModsAndOtherPresets()
        {
            string original = MusterPresetFormat.HeaderLine + "\nOld|empire|modded_troop=4;t1=2\nOther|vlandia|v1=1\n";

            string text = MusterPresetFile.Upsert(original, Preset("New", "empire", "t1", 9));

            MusterPresetParseResult parsed = MusterPresetFormat.Parse(text, null);
            Assert.Equal(0, parsed.RejectedLines);
            Assert.Equal(3, parsed.Presets.Count);
            Assert.Equal(4, parsed.Presets[0].Plan.GetTarget("modded_troop"));
            Assert.Equal(1, parsed.Presets[1].Plan.GetTarget("v1"));
            Assert.Equal(9, parsed.Presets[2].Plan.GetTarget("t1"));
        }

        [Fact]
        public void Upsert_SameName_ReplacesInPlace()
        {
            string original = MusterPresetFormat.HeaderLine + "\nA|empire|t1=1\nB|empire|t1=2\n";

            string text = MusterPresetFile.Upsert(original, Preset("A", "empire", "t1", 7));

            Assert.Equal(MusterPresetFormat.HeaderLine + "\nA|empire|t1=7\nB|empire|t1=2\n", text);
        }

        [Fact]
        public void Upsert_PreservesMalformedAndCommentLinesVerbatim()
        {
            string original = "# my note\nbroken line without fields\nA|empire|t1=1\nC|empire|oops\n";

            string text = MusterPresetFile.Upsert(original, Preset("B", "empire", "t1", 2));

            Assert.Contains("# my note\n", text);
            Assert.Contains("broken line without fields\n", text);
            Assert.Contains("C|empire|oops\n", text);
            Assert.Equal(2, MusterPresetFormat.Parse(text, null).Presets.Count);
        }

        [Fact]
        public void Upsert_SanitisedNameMatchesTheStoredForm()
        {
            string first = MusterPresetFile.Upsert(null, Preset("#x|y", "empire", "t1", 1));
            string second = MusterPresetFile.Upsert(first, Preset("#x|y", "empire", "t1", 5));

            MusterPresetParseResult parsed = MusterPresetFormat.Parse(second, null);
            Assert.Single(parsed.Presets);
            Assert.Equal("_x y", parsed.Presets[0].Name);
            Assert.Equal(5, parsed.Presets[0].Plan.GetTarget("t1"));
        }

        [Fact]
        public void Delete_RemovesOnlyThatPresetAndKeepsEverythingElse()
        {
            string original = "# note\nbad|line\nA|empire|modded=1\nB|empire|t1=2\n";

            string result;
            bool removed = MusterPresetFile.Delete(original, "A", out result);

            Assert.True(removed);
            Assert.Equal("# note\nbad|line\nB|empire|t1=2\n", result);
        }

        [Fact]
        public void Delete_UnknownName_ReportsFalse()
        {
            string result;

            Assert.False(MusterPresetFile.Delete("A|empire|t1=1\n", "Z", out result));
            Assert.False(MusterPresetFile.Delete(null, "Z", out result));
        }

        [Fact]
        public void PresetName_IsSanitisedLikeTheSerialisedForm()
        {
            var preset = new MusterPreset("  #a|b\n c ", new MusterPlan("empire", null));

            Assert.Equal("_a b  c", preset.Name);
            Assert.Equal(preset.Name, MusterPresetFormat.Parse(MusterPresetFormat.Serialize(new[] { preset }), null).Presets[0].Name);
            Assert.Equal(MusterPreset.DefaultName, new MusterPreset(" | ", null).Name);
        }
    }
}
