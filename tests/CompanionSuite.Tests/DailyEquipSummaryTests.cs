using CompanionSuite.Equip;
using Xunit;

namespace CompanionSuite.Tests
{
    public class DailyEquipSummaryTests
    {
        [Fact]
        public void NothingRecorded_NoReport()
        {
            Assert.Empty(new DailyEquipSummary().TakeReport(5));
        }

        [Fact]
        public void ChangesOfTheSameHeroMerge_OrderOfFirstAppearanceKept()
        {
            var summary = new DailyEquipSummary();
            summary.Record(5, "Ana", 1);
            summary.Record(5, "Bor", 1);
            summary.Record(5, "Ana", 1);

            var report = summary.TakeReport(5);

            Assert.Equal(2, report.Count);
            Assert.Equal("Ana", report[0].HeroName);
            Assert.Equal(2, report[0].Slots);
            Assert.Equal("Bor", report[1].HeroName);
            Assert.Equal(1, report[1].Slots);
        }

        [Fact]
        public void OneReportPerDay()
        {
            var summary = new DailyEquipSummary();
            summary.Record(5, "Ana", 2);

            Assert.Single(summary.TakeReport(5));
            summary.Record(5, "Bor", 1);
            Assert.Empty(summary.TakeReport(5));
        }

        [Fact]
        public void NextDayStartsFresh()
        {
            var summary = new DailyEquipSummary();
            summary.Record(5, "Ana", 2);
            summary.TakeReport(5);

            summary.Record(6, "Bor", 1);
            var report = summary.TakeReport(6);

            Assert.Single(report);
            Assert.Equal("Bor", report[0].HeroName);
        }

        [Fact]
        public void ZeroSlotsAndOtherDaysAreIgnored()
        {
            var summary = new DailyEquipSummary();
            summary.Record(5, "Ana", 0);

            Assert.Empty(summary.TakeReport(5));

            summary.Record(5, "Ana", 1);
            Assert.Empty(summary.TakeReport(4));
        }
    }
}
