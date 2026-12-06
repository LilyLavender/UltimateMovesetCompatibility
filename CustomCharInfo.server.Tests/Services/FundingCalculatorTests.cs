using CustomCharInfo.server.Services;
using Xunit;

namespace CustomCharInfo.server.Tests.Services
{
    public class FundingCalculatorTests
    {
        private static DateOnly M(int year, int month) => new(year, month, 1);

        private static readonly (DateOnly, decimal)[] Thirty = { (M(2026, 10), 30m) };

        [Fact]
        public void PaysMonthsInOrder_AndTargetsTheFirstUncovered()
        {
            var result = FundingCalculator.Calculate(M(2026, 10), Thirty, 78m, new DateOnly(2026, 12, 5))!;

            Assert.Equal(3, result.Months.Count);
            Assert.All(result.Months.Take(2), m => Assert.Equal(FundingCalculator.Funded, m.Status));
            Assert.Equal(M(2026, 12), result.Target.Month);
            Assert.Equal(18m, result.Target.Covered);
            Assert.Equal(FundingCalculator.InProgress, result.Target.Status);
            Assert.Null(result.FundedThrough);
        }

        [Fact]
        public void FundedAhead_TargetsAFutureMonth()
        {
            var result = FundingCalculator.Calculate(M(2026, 10), Thirty, 158m, new DateOnly(2026, 12, 5))!;

            Assert.Equal(M(2027, 3), result.Target.Month);
            Assert.Equal(8m, result.Target.Covered);
            Assert.Equal(FundingCalculator.InProgress, result.Target.Status);
            Assert.Equal(M(2027, 2), result.FundedThrough);
        }

        [Fact]
        public void ExactlyCoveredCurrentMonth_NextMonthIsUpcoming()
        {
            var result = FundingCalculator.Calculate(M(2026, 10), Thirty, 90m, new DateOnly(2026, 12, 5))!;

            Assert.Equal(M(2027, 1), result.Target.Month);
            Assert.Equal(0m, result.Target.Covered);
            Assert.Equal(FundingCalculator.Upcoming, result.Target.Status);
            Assert.Equal(M(2026, 12), result.FundedThrough);
        }

        [Fact]
        public void BehindOnAPastMonth_HasNoFundedThrough()
        {
            var result = FundingCalculator.Calculate(M(2026, 10), Thirty, 40m, new DateOnly(2026, 12, 5))!;

            Assert.Equal(M(2026, 11), result.Target.Month);
            Assert.Equal(10m, result.Target.Covered);
            Assert.Null(result.FundedThrough);
        }

        [Fact]
        public void CostChangesApplyFromTheirMonth()
        {
            var costs = new[] { (M(2026, 10), 30m), (M(2026, 12), 40m) };

            var result = FundingCalculator.Calculate(M(2026, 10), costs, 75m, new DateOnly(2026, 12, 5))!;

            Assert.Equal(new[] { 30m, 30m, 40m }, result.Months.Select(m => m.Cost));
            Assert.Equal(15m, result.Target.Covered);
        }

        [Fact]
        public void StartsWhereCostsDo_WhenTheStartMonthIsEarlier()
        {
            var result = FundingCalculator.Calculate(M(2026, 8), Thirty, 0m, new DateOnly(2026, 12, 5))!;

            Assert.Equal(M(2026, 10), Assert.Single(result.Months).Month);
        }

        [Fact]
        public void NoCost_MeansNothingToShow()
        {
            Assert.Null(FundingCalculator.Calculate(M(2026, 10), Array.Empty<(DateOnly, decimal)>(), 50m, new DateOnly(2026, 12, 5)));
        }
    }
}
