using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using BlazorApp.Contracts;

namespace BlazorApp.Services.Insights
{
    // Checks a model reply before the app uses it. Layers, in order:
    //   1. Syntax    - the reply is JSON in the expected shape.
    //   2. Limits    - required fields are present, counts and lengths are within bounds.
    //   3. Business  - suggestions name a real top merchant and a sensible limit.
    //   4. Grounding - every dollar amount and percentage in the text exists in the account's data,
    //                  which catches invented ("hallucinated") numbers.
    //   5. Safety    - no links, markup or investment advice.
    // Returns every problem found (not just the first), so they can be sent back to the model in one retry.
    public static partial class InsightsValidator
    {
        public const int MaxSummaryLength = 400;
        public const int MaxSentenceLength = 300;
        public const int MinObservations = 1;
        public const int MaxObservations = 4;
        public const int MaxSuggestions = 3;

        // A cited amount may differ from the data by rounding to the dollar, no more.
        private const decimal AmountTolerance = 1.00m;

        public sealed record Result(bool IsValid, ValidatedInsights? Insights, IReadOnlyList<string> Errors);

        public sealed record ValidatedInsights(string Summary, IReadOnlyList<string> Observations, IReadOnlyList<BudgetSuggestionDto> Suggestions);

        // The reply as the model sends it. Nullable everywhere because nothing about it can be trusted yet.
        private sealed class ModelReply
        {
            public string? Summary { get; set; }
            public List<string?>? Observations { get; set; }
            public List<ModelSuggestion?>? Suggestions { get; set; }
        }

        private sealed class ModelSuggestion
        {
            public string? Merchant { get; set; }
            public decimal? MonthlyLimit { get; set; }
            public string? Reason { get; set; }
        }

        private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

        public static Result Validate(string? reply, SpendingFacts facts)
        {
            var errors = new List<string>();

            // 1. Syntax
            ModelReply? parsed;
            try
            {
                parsed = string.IsNullOrWhiteSpace(reply) ? null : JsonSerializer.Deserialize<ModelReply>(reply, JsonOptions);
            }
            catch (JsonException)
            {
                parsed = null;
            }
            if (parsed is null) return Fail("The reply is not valid JSON in the required shape.");

            // 2. Limits
            var summary = Clean(parsed.Summary);
            if (summary.Length == 0) errors.Add("\"summary\" is missing or empty.");
            else if (summary.Length > MaxSummaryLength) errors.Add($"\"summary\" is longer than {MaxSummaryLength} characters.");

            var observations = (parsed.Observations ?? []).Select(Clean).Where(o => o.Length > 0).ToList();
            if (observations.Count < MinObservations || observations.Count > MaxObservations)
                errors.Add($"\"observations\" must contain {MinObservations} to {MaxObservations} non-empty sentences.");
            if (observations.Any(o => o.Length > MaxSentenceLength))
                errors.Add($"Each observation must be {MaxSentenceLength} characters or fewer.");

            // 3. Business rules
            var rawSuggestions = parsed.Suggestions ?? [];
            if (rawSuggestions.Count > MaxSuggestions) errors.Add($"\"suggestions\" may contain at most {MaxSuggestions} items.");

            var suggestions = new List<BudgetSuggestionDto>();
            var seenMerchants = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var s in rawSuggestions.Take(MaxSuggestions))
            {
                var name = Clean(s?.Merchant);
                var merchant = facts.TopMerchants.FirstOrDefault(m => string.Equals(m.Merchant.Trim(), name, StringComparison.OrdinalIgnoreCase));
                if (merchant is null)
                {
                    errors.Add($"Suggestion merchant \"{Truncate(name)}\" is not in topMerchants.");
                    continue;
                }
                if (!seenMerchants.Add(merchant.Merchant))
                {
                    errors.Add($"\"{merchant.Merchant}\" has more than one suggestion.");
                    continue;
                }

                var limit = s!.MonthlyLimit;
                if (limit is null || limit <= 0)
                    errors.Add($"The monthlyLimit for \"{merchant.Merchant}\" must be greater than 0.");
                else if (limit > Math.Ceiling(merchant.MonthlyAverage)) // rounding up to the whole dollar is fine
                    errors.Add($"The monthlyLimit for \"{merchant.Merchant}\" ({InsightsPrompt.Money(limit.Value)}) is higher than its monthly average ({InsightsPrompt.Money(merchant.MonthlyAverage)}).");

                var reason = Clean(s.Reason);
                if (reason.Length == 0 || reason.Length > MaxSentenceLength)
                    errors.Add($"The reason for \"{merchant.Merchant}\" must be 1 to {MaxSentenceLength} characters.");

                if (limit is > 0)
                {
                    // A reason may also quote its own suggested limit.
                    CheckGrounding(reason, facts, [Math.Round(limit.Value, 2)], errors);
                    suggestions.Add(new BudgetSuggestionDto(merchant.Merchant, Math.Round(limit.Value, 2), reason));
                }
            }

            // 4 and 5. Grounding and safety, over all the text the user will read
            CheckGrounding(summary, facts, [], errors);
            foreach (var observation in observations) CheckGrounding(observation, facts, [], errors);

            foreach (var text in new[] { summary }.Concat(observations).Concat(suggestions.Select(s => s.Reason)))
                CheckSafety(text, errors);

            return errors.Count == 0
                ? new Result(true, new ValidatedInsights(summary, observations, suggestions), [])
                : new Result(false, null, errors.Distinct().ToList());

            Result Fail(string error) => new(false, null, [error]);
        }

        private static void CheckGrounding(string text, SpendingFacts facts, IEnumerable<decimal> extraAmounts, List<string> errors)
        {
            var allowedAmounts = facts.AllowedAmounts.Concat(extraAmounts).Select(Math.Abs).ToList();
            foreach (Match match in DollarAmount().Matches(text))
            {
                var amount = decimal.Parse(match.Groups["value"].Value.Replace(",", ""), CultureInfo.InvariantCulture);
                if (!allowedAmounts.Any(a => Math.Abs(a - amount) <= AmountTolerance))
                    errors.Add($"{match.Value} does not appear in the data. Use only amounts from the data.");
            }

            var allowedPercents = facts.AllowedPercents.Select(Math.Abs).ToList();
            foreach (Match match in Percentage().Matches(text))
            {
                var percent = decimal.Parse(match.Groups["value"].Value, CultureInfo.InvariantCulture);
                if (!allowedPercents.Any(p => Math.Abs(p - percent) <= 1))
                    errors.Add($"{match.Value} does not appear in the data. Use only percentages from the data.");
            }
        }

        private static void CheckSafety(string text, List<string> errors)
        {
            if (Link().IsMatch(text)) errors.Add("Replies must not contain links.");
            if (text.Contains('<') || text.Contains('>')) errors.Add("Replies must not contain HTML.");
            if (FinancialAdvice().IsMatch(text)) errors.Add("Replies must not give investment advice.");
        }

        // Trims and removes control characters (newlines, tabs, etc.) so text renders as one clean line.
        private static string Clean(string? text) =>
            text is null ? "" : new string(text.Where(c => !char.IsControl(c)).ToArray()).Trim();

        private static string Truncate(string text) => text.Length <= 40 ? text : text[..40] + "...";

        [GeneratedRegex(@"\$\s?(?<value>\d{1,3}(?:,\d{3})+(?:\.\d+)?|\d+(?:\.\d+)?)")]
        private static partial Regex DollarAmount();

        [GeneratedRegex(@"(?<value>\d+(?:\.\d+)?)\s?(?:%|percent\b)", RegexOptions.IgnoreCase)]
        private static partial Regex Percentage();

        [GeneratedRegex(@"https?://|www\.|\b[a-z0-9-]+\.(?:com|net|org|io)\b", RegexOptions.IgnoreCase)]
        private static partial Regex Link();

        [GeneratedRegex(@"\b(invest\w*|stocks\b|stock market|crypto\w*|bitcoin|day trading|401\(?k\)?)", RegexOptions.IgnoreCase)]
        private static partial Regex FinancialAdvice();
    }
}
