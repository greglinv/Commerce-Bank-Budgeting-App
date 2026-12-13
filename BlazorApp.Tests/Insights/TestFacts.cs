using System.Text.Json;
using BlazorApp.Services.Insights;

namespace BlazorApp.Tests.Insights
{
    // Account data shared by the insights tests (the same figures as a sample-data Savings account).
    //   Total $4,964.56, average $827.43/month, December up 6% from November,
    //   Grocery Store $2,267.88 ($377.98/month, 46%), Restaurant $900.00 ($150.00/month, 18%),
    //   "December" goal: $270.00 of $300.00 spent (90%), $30.00 remaining.
    internal static class TestFacts
    {
        public static SpendingFacts Typical() => new(
            "Savings",
            1000.00m,
            [
                new MonthTotal(2026, 7, 772.57m),
                new MonthTotal(2026, 8, 810.96m),
                new MonthTotal(2026, 9, 790.09m),
                new MonthTotal(2026, 10, 838.77m),
                new MonthTotal(2026, 11, 852.29m),
                new MonthTotal(2026, 12, 899.88m)
            ],
            [
                new MerchantTotal("Grocery Store", 2267.88m, 377.98m, 24, 46),
                new MerchantTotal("Restaurant", 900.00m, 150.00m, 18, 18)
            ],
            [new GoalProgress("December", 300.00m, 270.00m, new DateTime(2026, 12, 1), new DateTime(2026, 12, 31))]);

        public static SpendingFacts NoSpending() => new("Checking", 50.00m, [new MonthTotal(2026, 12, 0)], [], []);

        // A reply that satisfies every rule for Typical().
        public const string ValidReply = """
            {
              "summary": "You spent $4,964.56 over the last 6 months, an average of $827.43 per month.",
              "observations": [
                "Your highest month was December 2026 at $899.88.",
                "Grocery Store is 46% of your spending.",
                "Your December goal has used 90% of its budget."
              ],
              "suggestions": [
                { "merchant": "Grocery Store", "monthlyLimit": 350, "reason": "Grocery Store averages $377.98 per month." }
              ]
            }
            """;

        // Builds a reply from parts, so each test changes only what it is testing.
        public static string Reply(
            string summary = "You spent $4,964.56 over the last 6 months.",
            string[]? observations = null,
            object[]? suggestions = null) =>
            JsonSerializer.Serialize(new
            {
                summary,
                observations = observations ?? ["Your highest month was December 2026 at $899.88."],
                suggestions = suggestions ?? []
            });

        public static object Suggestion(string merchant, decimal monthlyLimit, string reason = "Keeps spending in check.") =>
            new { merchant, monthlyLimit, reason };
    }
}
