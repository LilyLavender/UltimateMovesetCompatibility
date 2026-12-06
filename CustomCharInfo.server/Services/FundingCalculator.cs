namespace CustomCharInfo.server.Services
{
    public sealed record FundingMonth(DateOnly Month, decimal Cost, decimal Covered, string Status);

    // Target is the first month not fully covered & last entry of Months
    public sealed record FundingResult(List<FundingMonth> Months, FundingMonth Target, DateOnly? FundedThrough);

    // Turns everything received into a month-by-month picture
    public static class FundingCalculator
    {
        public const string Funded = "funded";
        public const string InProgress = "in-progress";
        public const string Upcoming = "upcoming";

        private const int MaxMonths = 1200;

        public static DateOnly FirstOfMonth(DateOnly date) => new(date.Year, date.Month, 1);

        public static FundingResult? Calculate(
            DateOnly startMonth,
            IEnumerable<(DateOnly EffectiveMonth, decimal AmountUsd)> costs,
            decimal totalReceived,
            DateOnly today)
        {
            var ordered = costs.OrderBy(c => c.EffectiveMonth).ToList();
            if (ordered.Count == 0 || ordered[^1].AmountUsd <= 0)
                return null;

            var current = FirstOfMonth(today);
            var month = FirstOfMonth(startMonth);
            if (ordered[0].EffectiveMonth > month)
                month = ordered[0].EffectiveMonth;
            var remaining = Math.Max(totalReceived, 0);
            var months = new List<FundingMonth>();

            for (var i = 0; i < MaxMonths; i++)
            {
                var cost = ordered.LastOrDefault(c => c.EffectiveMonth <= month).AmountUsd;
                if (remaining >= cost)
                {
                    months.Add(new FundingMonth(month, cost, cost, Funded));
                    remaining -= cost;
                    month = month.AddMonths(1);
                    continue;
                }

                var status = month > current && remaining == 0 ? Upcoming : InProgress;
                var target = new FundingMonth(month, cost, remaining, status);
                months.Add(target);

                var lastFunded = month.AddMonths(-1);
                DateOnly? fundedThrough = months.Count > 1 && lastFunded >= current ? lastFunded : null;
                return new FundingResult(months, target, fundedThrough);
            }

            return null;
        }
    }
}
