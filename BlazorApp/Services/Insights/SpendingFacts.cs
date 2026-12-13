using System.Globalization;

namespace BlazorApp.Services.Insights
{
    // The facts about one account that insights may be based on. The model is given exactly these values,
    // and the validator only accepts dollar amounts and percentages that appear here (see AllowedAmounts).
    public sealed record SpendingFacts(
        string AccountType,
        decimal Balance,
        IReadOnlyList<MonthTotal> Months,           // Oldest first; every month in the window, including $0 months
        IReadOnlyList<MerchantTotal> TopMerchants,  // Largest total first
        IReadOnlyList<GoalProgress> Goals)
    {
        public decimal TotalSpent => Months.Sum(m => m.Total);

        public decimal AverageMonthly => Months.Count == 0 ? 0 : Math.Round(TotalSpent / Months.Count, 2);

        public bool HasSpending => TotalSpent > 0;

        // Change from the second-to-last month to the last month, in whole percent. Null if there's no base to compare.
        public int? LatestMonthChangePercent =>
            Months.Count >= 2 && Months[^2].Total > 0
                ? (int)Math.Round((Months[^1].Total - Months[^2].Total) / Months[^2].Total * 100, MidpointRounding.AwayFromZero)
                : null;

        public IEnumerable<decimal> AllowedAmounts =>
            new[] { Balance, TotalSpent, AverageMonthly }
                .Concat(Months.Select(m => m.Total))
                .Concat(TopMerchants.SelectMany(m => new[] { m.Total, m.MonthlyAverage }))
                .Concat(Goals.SelectMany(g => new[] { g.Budget, g.Spent, g.Remaining }));

        public IEnumerable<int> AllowedPercents =>
            TopMerchants.Select(m => m.ShareOfSpendingPercent)
                .Concat(Goals.Select(g => g.UsedPercent))
                .Concat(LatestMonthChangePercent is int change ? new[] { change, Math.Abs(change) } : []);
    }

    public sealed record MonthTotal(int Year, int Month, decimal Total)
    {
        public string Label => new DateTime(Year, Month, 1).ToString("MMMM yyyy", CultureInfo.InvariantCulture);
    }

    public sealed record MerchantTotal(string Merchant, decimal Total, decimal MonthlyAverage, int Count, int ShareOfSpendingPercent);

    public sealed record GoalProgress(string Name, decimal Budget, decimal Spent, DateTime Start, DateTime End)
    {
        public decimal Remaining => Budget - Spent;
        public int UsedPercent => Budget <= 0 ? 0 : (int)Math.Round(Spent / Budget * 100, MidpointRounding.AwayFromZero);
    }
}
