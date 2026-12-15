using System;
using System.Collections.Generic;
using System.Linq;
using CompanionSuite.Muster;
using Xunit;

namespace CompanionSuite.Tests
{
    public class MusterPresetFormatTests
    {
        private static MusterPreset Preset(string name, string culture, params object[] idCount)
        {
            var d = new Dictionary<string, int>();
            for (int i = 0; i < idCount.Length; i += 2) d[(string)idCount[i]] = (int)idCount[i + 1];
            return new MusterPreset(name, new MusterPlan(culture, d));
        }

        // ---- AC5: round trip ----

        [Fact]
        public void RoundTrip_SinglePreset()
        {
            var text = MusterPresetFormat.Serialize(new[] { Preset("Siege", "empire", "guard", 20, "sharp", 10) });
            var r = MusterPresetFormat.Parse(text, null);
            Assert.Equal(0, r.RejectedLines);
            Assert.Equal(1, r.Presets.Count);
            Assert.Equal("Siege", r.Presets[0].Name);
            Assert.Equal("empire", r.Presets[0].Plan.CultureId);
            Assert.Equal(20, r.Presets[0].Plan.GetTarget("guard"));
            Assert.Equal(10, r.Presets[0].Plan.GetTarget("sharp"));
            Assert.Equal(2, r.Presets[0].Plan.Targets.Count);
        }

        [Fact]
        public void RoundTrip_MultiplePresets_KeepOrder()
        {
            var text = MusterPresetFormat.Serialize(new[]
            {
                Preset("B first", "vlandia", "knight", 5),
                Preset("A second", "empire", "guard", 1),
            });
            var r = MusterPresetFormat.Parse(text, null);
            Assert.Equal(new[] { "B first", "A second" }, r.Presets.Select(p => p.Name).ToArray());
            Assert.Equal("vlandia", r.Presets[0].Plan.CultureId);
        }

        [Fact]
        public void RoundTrip_EmptyPlan()
        {
            var text = MusterPresetFormat.Serialize(new[] { Preset("Nothing", "empire") });
            var r = MusterPresetFormat.Parse(text, null);
            Assert.Equal(1, r.Presets.Count);
            Assert.True(r.Presets[0].Plan.IsEmpty);
            Assert.Equal(0, r.RejectedLines);
        }

        [Fact]
        public void RoundTrip_NameWithSpacesAndUnicode()
        {
            var text = MusterPresetFormat.Serialize(new[] { Preset("Mein Plan äö", "empire", "guard", 3) });
            Assert.Equal("Mein Plan äö", MusterPresetFormat.Parse(text, null).Presets[0].Name);
        }

        [Fact]
        public void Serialize_IsDeterministic_AndSortsTroopsByOrdinalId()
        {
            var a = MusterPresetFormat.Serialize(new[] { Preset("P", "c", "sharp", 1, "guard", 2) });
            var b = MusterPresetFormat.Serialize(new[] { Preset("P", "c", "guard", 2, "sharp", 1) });
            Assert.Equal(a, b);
            Assert.True(a.IndexOf("guard", StringComparison.Ordinal) < a.IndexOf("sharp", StringComparison.Ordinal));
        }

        [Fact]
        public void Serialize_NameWithSeparatorOrLineBreak_StillParsesAsOnePreset()
        {
            var text = MusterPresetFormat.Serialize(new[] { Preset("a|b\nc", "empire", "guard", 3) });
            var r = MusterPresetFormat.Parse(text, null);
            Assert.Equal(1, r.Presets.Count);
            Assert.Equal(0, r.RejectedLines);
            Assert.Equal(3, r.Presets[0].Plan.GetTarget("guard"));
            Assert.DoesNotContain("|", r.Presets[0].Name);
            Assert.DoesNotContain("\n", r.Presets[0].Name);
        }

        [Fact]
        public void Serialize_NullOrEmpty_GivesParsableEmpty()
        {
            Assert.Empty(MusterPresetFormat.Parse(MusterPresetFormat.Serialize(null), null).Presets);
            Assert.Empty(MusterPresetFormat.Parse(MusterPresetFormat.Serialize(new MusterPreset[0]), null).Presets);
        }

        [Fact]
        public void Serialize_StartsWithVersionHeader_AndItRoundTrips()
        {
            var text = MusterPresetFormat.Serialize(new[] { Preset("Siege", "empire", "guard", 2) });
            Assert.StartsWith("# CompanionSuite muster presets v1\n", text);
            var r = MusterPresetFormat.Parse(text, null);
            Assert.Equal(0, r.RejectedLines);
            Assert.Equal(1, r.Presets.Count);
            Assert.Equal(0, MusterPresetFormat.Parse(MusterPresetFormat.Serialize(new MusterPreset[0]), null).RejectedLines);
        }

        [Fact]
        public void Parse_FourFieldLine_FutureSharesFormat_IsRejected()
        {
            var r = MusterPresetFormat.Parse("Mix|empire|guard=2|shares:Infantry=50;Ranged=50\n", null);
            Assert.Empty(r.Presets);
            Assert.Equal(1, r.RejectedLines);
        }

        [Fact]
        public void RoundTrip_NameStartingWithHash_IsNotLost()
        {
            var text = MusterPresetFormat.Serialize(new[] { Preset("  #1 Siege", "empire", "guard", 2) });
            var r = MusterPresetFormat.Parse(text, null);
            Assert.Equal(0, r.RejectedLines);
            Assert.Equal(1, r.Presets.Count);
            Assert.Equal("_1 Siege", r.Presets[0].Name);
            Assert.Equal(2, r.Presets[0].Plan.GetTarget("guard"));
        }

        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData(null)]
        public void Preset_BlankName_BecomesDefaultName_AndRoundTrips(string name)
        {
            var preset = Preset(name, "empire", "guard", 1);
            Assert.Equal(MusterPreset.DefaultName, preset.Name);
            var r = MusterPresetFormat.Parse(MusterPresetFormat.Serialize(new[] { preset }), null);
            Assert.Equal(0, r.RejectedLines);
            Assert.Equal(MusterPreset.DefaultName, r.Presets[0].Name);
        }

        [Fact]
        public void Serialize_SkipsTroopIdsThatCannotBeRepresented()
        {
            var text = MusterPresetFormat.Serialize(new[]
            {
                Preset("P", "c", "a;b", 1, "c=d", 2, "e|f", 3, "g\nh", 4, " pad", 5, "ok", 6, "z", 7),
            });
            var r = MusterPresetFormat.Parse(text, null);
            Assert.Equal(0, r.RejectedLines);
            Assert.Equal(new[] { "ok", "z" }, r.Presets[0].Plan.Targets.Keys.OrderBy(k => k, StringComparer.Ordinal).ToArray());
        }

        [Fact]
        public void Serialize_OnlyUnrepresentableIds_GivesEmptyPlanLine()
        {
            var text = MusterPresetFormat.Serialize(new[] { Preset("P", "c", "a;b", 1, "ok", 2) });
            Assert.DoesNotContain(";", text);
            Assert.Equal(2, MusterPresetFormat.Parse(text, null).Presets[0].Plan.GetTarget("ok"));
        }

        [Fact]
        public void Parse_HandEditedWhitespace_IsTrimmed()
        {
            var r = MusterPresetFormat.Parse("  Name  |  culture  |  a = 1 ; b= 2 \n", null);
            Assert.Equal(0, r.RejectedLines);
            Assert.Equal("Name", r.Presets[0].Name);
            Assert.Equal("culture", r.Presets[0].Plan.CultureId);
            Assert.Equal(1, r.Presets[0].Plan.GetTarget("a"));
            Assert.Equal(2, r.Presets[0].Plan.GetTarget("b"));
        }

        [Fact]
        public void Parse_SplitsOnLoneCarriageReturn()
        {
            var r = MusterPresetFormat.Parse("A|c|x=1\rB|c|y=2", null);
            Assert.Equal(new[] { "A", "B" }, r.Presets.Select(p => p.Name).ToArray());
            Assert.Equal(0, r.RejectedLines);
        }

        [Fact]
        public void Parse_StripsLeadingBom()
        {
            var r = MusterPresetFormat.Parse("\uFEFFA|c|x=1\n", null);
            Assert.Equal(0, r.RejectedLines);
            Assert.Equal("A", r.Presets[0].Name);
        }

        [Fact]
        public void Parse_ThrowingKnownTroopPredicate_RejectsOnlyThatLine()
        {
            Func<string, bool> known = id =>
            {
                if (id == "boom") throw new InvalidOperationException();
                return true;
            };
            var r = MusterPresetFormat.Parse("A|c|boom=1\nB|c|ok=1\n", known);
            Assert.Equal(1, r.RejectedLines);
            Assert.Equal(new[] { "B" }, r.Presets.Select(p => p.Name).ToArray());
        }

        // ---- AC5: unknown troop ids ----

        [Fact]
        public void Parse_UnknownTroopIds_AreIgnored_LineKept()
        {
            var tree = new MusterTestTree();
            var text = "Plan|test|guard=5;ghost=7;sharp=2";
            var r = MusterPresetFormat.Parse(text, id => tree.Get(id) != null);
            Assert.Equal(0, r.RejectedLines);
            Assert.Equal(1, r.Presets.Count);
            var plan = r.Presets[0].Plan;
            Assert.Equal(2, plan.Targets.Count);
            Assert.Equal(5, plan.GetTarget("guard"));
            Assert.Equal(0, plan.GetTarget("ghost"));
        }

        [Fact]
        public void Parse_NullKnownPredicate_AcceptsAllIds()
        {
            var r = MusterPresetFormat.Parse("Plan|test|ghost=7", null);
            Assert.Equal(7, r.Presets[0].Plan.GetTarget("ghost"));
        }

        [Fact]
        public void Parse_AllIdsUnknown_GivesEmptyPlan()
        {
            var r = MusterPresetFormat.Parse("Plan|test|ghost=7", id => false);
            Assert.Equal(1, r.Presets.Count);
            Assert.True(r.Presets[0].Plan.IsEmpty);
        }

        // ---- AC5: malformed lines ----

        [Theory]
        [InlineData("just some text")]
        [InlineData("Plan|test")]
        [InlineData("Plan|test|guard=5|extra")]
        [InlineData("|test|guard=5")]
        [InlineData("Plan||guard=5")]
        [InlineData("Plan|test|guard")]
        [InlineData("Plan|test|guard=abc")]
        [InlineData("Plan|test|guard=-3")]
        [InlineData("Plan|test|guard=0")]
        [InlineData("Plan|test|=5")]
        [InlineData("Plan|test|guard=99999999999999999999")]
        [InlineData("Plan|test|guard=5;;sharp=2")]
        [InlineData("Plan|test|guard=1;guard=2")]
        public void Parse_MalformedLine_IsRejected_WithoutException(string line)
        {
            var r = MusterPresetFormat.Parse(line, null);
            Assert.Empty(r.Presets);
            Assert.Equal(1, r.RejectedLines);
        }

        [Fact]
        public void Parse_MalformedLine_DoesNotAffectValidNeighbours()
        {
            var text = "Good1|test|guard=5\nGARBAGE\nGood2|test|sharp=1\n";
            var r = MusterPresetFormat.Parse(text, null);
            Assert.Equal(new[] { "Good1", "Good2" }, r.Presets.Select(p => p.Name).ToArray());
            Assert.Equal(1, r.RejectedLines);
        }

        [Fact]
        public void Parse_MalformedEntry_RejectsWholeLine_NoPartialPreset()
        {
            var r = MusterPresetFormat.Parse("Plan|test|guard=5;sharp=oops", null);
            Assert.Empty(r.Presets);
            Assert.Equal(1, r.RejectedLines);
        }

        // ---- AC5: empty / noise input ----

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   \n\n  \r\n")]
        public void Parse_EmptyInput_GivesNothing(string text)
        {
            var r = MusterPresetFormat.Parse(text, null);
            Assert.Empty(r.Presets);
            Assert.Equal(0, r.RejectedLines);
        }

        [Fact]
        public void Parse_CommentsAndBlankLines_AreIgnoredAndNotRejected()
        {
            var text = "# my presets\n\nPlan|test|guard=5\n   \n# end";
            var r = MusterPresetFormat.Parse(text, null);
            Assert.Equal(1, r.Presets.Count);
            Assert.Equal(0, r.RejectedLines);
        }

        [Fact]
        public void Parse_AcceptsCrLfLineEndings()
        {
            var r = MusterPresetFormat.Parse("A|test|guard=1\r\nB|test|sharp=2\r\n", null);
            Assert.Equal(2, r.Presets.Count);
            Assert.Equal(0, r.RejectedLines);
        }

        [Fact]
        public void Parse_DuplicateName_LaterReplacesEarlierAtEarlierPosition()
        {
            var r = MusterPresetFormat.Parse("A|test|guard=1\nB|test|guard=2\nA|test|guard=9", null);
            Assert.Equal(new[] { "A", "B" }, r.Presets.Select(p => p.Name).ToArray());
            Assert.Equal(9, r.Presets[0].Plan.GetTarget("guard"));
        }

        [Fact]
        public void Parse_BinaryNoise_DoesNotThrow()
        {
            var r = MusterPresetFormat.Parse("\0\0|||;;;===\u0001\n|||\n=\n;", null);
            Assert.Empty(r.Presets);
            Assert.True(r.RejectedLines > 0);
        }
    }
}
