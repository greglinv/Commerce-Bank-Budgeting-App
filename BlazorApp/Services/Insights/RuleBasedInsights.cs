using BlazorApp.Contracts;
using static BlazorApp.Services.Insights.InsightsPrompt;

namespace BlazorApp.Services.Insights
{
    // Insights calculated directly from the data, with no model involved. Used when AI is turned off
    // (e.g. on Azure), when Ollama can't be reached, or when the model's answers fail validation,
    // so the feature always returns something correct.
    public static class RuleBasedInsights
    {
        public static InsightsValidator.ValidatedInsights Build(SpendingFacts facts)
        {
            if (!facts.HasSpending)
            {
                return new InsightsValidator.ValidatedInsights(
                    $"There is no spending on this {facts.AccountType} account in the last {facts.Months.Count} months.",
                    ["Add transactions on the Dashboard, or load sample data, to see insights."],
                    []);
            }

            var summary = $"You spent {Money(facts.TotalSpent)} over the last {facts.Months.Count} months, " +
                          $"an average of {Money(facts.AverageMonthly)} per month.";

            var observations = new List<string>();

            var highest = facts.Months.MaxBy(m => m.Total)!;
            observations.Add($"Your highest month was {highest.Label} at {Money(highest.Total)}.");

            if (facts.LatestMonthChangePercent is int change && change != 0)
            {
                var latest = facts.Months[^1];
                observations.Add($"{latest.Label} spending is {(change > 0 ? "up" : "down")} {Math.Abs(change)}% from the month before, at {Money(latest.Total)}.");
            }

            if (facts.TopMerchants.FirstOrDefault() is { } top)
                observations.Add($"{top.Merchant} is your largest expense at {Money(top.Total)}, {top.ShareOfSpendingPercent}% of your spending.");

            // The goal closest to (or over) its budget.
            if (facts.Goals.Where(g => g.UsedPercent >= 80).MaxBy(g => g.UsedPercent) is { } goal)
                observations.Add($"Your \"{goal.Name}\" goal has used {goal.UsedPercent}% of its {Money(goal.Budget)} budget.");

            // Suggest a limit slightly below the current average for the two biggest merchants.
            var suggestions = facts.TopMerchants
                .Where(m => m.MonthlyAverage >= 10)
                .Take(2)
                .Select(m => new BudgetSuggestionDto(
                    m.Merchant,
                    Math.Floor(m.MonthlyAverage * 0.9m),
                    $"A little below your current average of {Money(m.MonthlyAverage)} per month."))
                .ToList();

            return new InsightsValidator.ValidatedInsights(summary, observations.Take(InsightsValidator.MaxObservations).ToList(), suggestions);
        }
    }
}
