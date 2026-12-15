using System.Collections.Generic;
using CompanionSuite.Muster;
using Xunit;

namespace CompanionSuite.Tests
{
    public class MusterPlanDescribeTests
    {
        [Fact]
        public void Describe_NullOrEmptyPlan_IsNone()
        {
            Assert.Equal("none", MusterPlan.Describe(null));
            Assert.Equal("none", MusterPlan.Describe(new MusterPlan("empire", new List<KeyValuePair<string, int>>())));
        }

        [Fact]
        public void Describe_ListsCultureTypeCountAndTotal()
        {
            var plan = new MusterPlan("empire", new[]
            {
                new KeyValuePair<string, int>("a", 10),
                new KeyValuePair<string, int>("b", 30),
                new KeyValuePair<string, int>("c", 0),
            });

            Assert.Equal("culture empire: 2 troop type(s), 40 troop(s)", MusterPlan.Describe(plan));
        }
    }
}
