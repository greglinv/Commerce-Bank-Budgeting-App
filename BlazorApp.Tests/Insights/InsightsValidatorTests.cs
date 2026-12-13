using System.Text.Json;
using BlazorApp.Services.Insights;
using static BlazorApp.Tests.Insights.TestFacts;

namespace BlazorApp.Tests.Insights
{
    public class InsightsValidatorTests
    {
        private static InsightsValidator.Result Validate(string reply) => InsightsValidator.Validate(reply, Typical());

        [Fact]
        public void Accepts_a_reply_that_follows_every_rule()
        {
            var result = Validate(ValidReply);

            Assert.True(result.IsValid, string.Join("; ", result.Errors));
            Assert.Equal(3, result.Insights!.Observations.Count);
            var suggestion = Assert.Single(result.Insights.Suggestions);
            Assert.Equal("Grocery Store", suggestion.Merchant);
            Assert.Equal(350m, suggestion.MonthlyLimit);
        }

        // 1. Syntax

        [Theory]
        [InlineData("")]
        [InlineData("Sure! Here are your insights: you spend a lot on groceries.")]
        [InlineData("{\"summary\": \"unfinished")]
        [InlineData("[1, 2, 3]")]
        public void Rejects_replies_that_are_not_json_in_the_expected_shape(string reply)
        {
            var result = Validate(reply);

            Assert.False(result.IsValid);
            Assert.Contains(result.Errors, e => e.Contains("not valid JSON"));
        }

        // 2. Limits

        [Fact]
        public void Rejects_a_missing_summary() =>
            Assert.Contains(Validate(Reply(summary: "  ")).Errors, e => e.Contains("\"summary\" is missing"));

        [Fact]
        public void Rejects_no_observations() =>
            Assert.Contains(Validate(Reply(observations: [])).Errors, e => e.Contains("\"observations\""));

        [Fact]
        public void Rejects_too_many_observations() =>
            Assert.Contains(Validate(Reply(observations: ["One.", "Two.", "Three.", "Four.", "Five."])).Errors,
                e => e.Contains("\"observations\""));

        [Fact]
        public void Rejects_an_overly_long_observation() =>
            Assert.Contains(Validate(Reply(observations: [new string('a', 301)])).Errors, e => e.Contains("300 characters"));

        [Fact]
        public void Removes_control_characters_from_text()
        {
            var result = Validate(Reply(summary: "You spent $4,964.56\nover the last 6 months.\t"));

            Assert.True(result.IsValid, string.Join("; ", result.Errors));
            Assert.Equal("You spent $4,964.56over the last 6 months.", result.Insights!.Summary);
        }

        // 3. Business rules

        [Fact]
        public void Rejects_a_suggestion_for_a_merchant_not_in_the_data() =>
            Assert.Contains(Validate(Reply(suggestions: [Suggestion("Gym Membership", 40)])).Errors,
                e => e.Contains("\"Gym Membership\" is not in topMerchants"));

        [Fact]
        public void Matches_merchant_names_ignoring_case_and_uses_the_real_name()
        {
            var result = Validate(Reply(suggestions: [Suggestion("grocery store", 350)]));

            Assert.True(result.IsValid, string.Join("; ", result.Errors));
            Assert.Equal("Grocery Store", result.Insights!.Suggestions[0].Merchant);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-50)]
        public void Rejects_a_limit_that_is_not_positive(decimal limit) =>
            Assert.Contains(Validate(Reply(suggestions: [Suggestion("Restaurant", limit)])).Errors, e => e.Contains("greater than 0"));

        [Fact]
        public void Rejects_a_limit_above_the_merchants_monthly_average() =>
            Assert.Contains(Validate(Reply(suggestions: [Suggestion("Grocery Store", 450)])).Errors,
                e => e.Contains("higher than its monthly average"));

        [Fact]
        public void Allows_a_limit_rounded_up_to_the_next_whole_dollar() =>
            Assert.True(Validate(Reply(suggestions: [Suggestion("Grocery Store", 378)])).IsValid);

        [Fact]
        public void Rejects_two_suggestions_for_the_same_merchant() =>
            Assert.Contains(Validate(Reply(suggestions: [Suggestion("Restaurant", 120), Suggestion("restaurant", 100)])).Errors,
                e => e.Contains("more than one suggestion"));

        // 4. Grounding: numbers must come from the data

        [Fact]
        public void Rejects_a_dollar_amount_that_is_not_in_the_data()
        {
            var result = Validate(Reply(observations: ["You could save $500.00 a month by cooking at home."]));

            Assert.False(result.IsValid);
            Assert.Contains(result.Errors, e => e.Contains("$500.00 does not appear in the data"));
        }

        [Fact]
        public void Rejects_a_percentage_that_is_not_in_the_data() =>
            Assert.Contains(Validate(Reply(observations: ["Restaurant spending grew 35% this year."])).Errors,
                e => e.Contains("35% does not appear in the data"));

        [Theory]
        [InlineData("Your highest month was December 2026 at $900.")]       // $899.88 rounded to the dollar
        [InlineData("Restaurant averages $150 per month.")]                // exact, without cents
        [InlineData("You have $30.00 left in your December goal.")]        // goal remaining
        [InlineData("Spending is down 6% compared with last month.")]      // change, either direction
        public void Accepts_amounts_and_percentages_from_the_data_within_rounding(string observation)
        {
            var result = Validate(Reply(observations: [observation]));

            Assert.True(result.IsValid, string.Join("; ", result.Errors));
        }

        [Fact]
        public void Lets_a_suggestion_reason_quote_its_own_limit() =>
            Assert.True(Validate(Reply(suggestions: [Suggestion("Restaurant", 120, "Aim for $120.00 instead of $150.00.")])).IsValid);

        [Fact]
        public void Rejects_the_example_numbers_from_the_prompt_being_copied() =>
            Assert.False(Validate(Reply(summary: "You spent $1,204.10 over the last 6 months, an average of $200.68 per month.")).IsValid);

        // 5. Safety

        [Theory]
        [InlineData("Compare rates at https://example.com before you shop.")]
        [InlineData("Try www.cheapgroceries.net for deals.")]
        public void Rejects_links(string observation) =>
            Assert.Contains(Validate(Reply(observations: [observation])).Errors, e => e.Contains("links"));

        [Fact]
        public void Rejects_html() =>
            Assert.Contains(Validate(Reply(observations: ["<script>alert('hi')</script>"])).Errors, e => e.Contains("HTML"));

        [Theory]
        [InlineData("Consider investing your savings in an index fund.")]
        [InlineData("Move some money into crypto.")]
        [InlineData("Put the extra into stocks.")]
        public void Rejects_investment_advice(string observation) =>
            Assert.Contains(Validate(Reply(observations: [observation])).Errors, e => e.Contains("investment advice"));

        [Fact]
        public void Does_not_mistake_everyday_words_for_investment_advice() =>
            Assert.True(Validate(Reply(observations: ["You stock up at Grocery Store about once a week."])).IsValid);

        // All problems are reported together, so one retry can fix them all.

        [Fact]
        public void Reports_every_problem_at_once()
        {
            var result = Validate(Reply(
                summary: "",
                observations: ["You spent $12,345.00 on coffee."],
                suggestions: [Suggestion("Casino", 10)]));

            Assert.True(result.Errors.Count >= 3, string.Join("; ", result.Errors));
        }

        // The fallback must meet the same standard as the model.

        [Fact]
        public void Rule_based_insights_pass_the_same_validation()
        {
            var facts = Typical();
            var insights = RuleBasedInsights.Build(facts);
            var asReply = JsonSerializer.Serialize(new
            {
                summary = insights.Summary,
                observations = insights.Observations,
                suggestions = insights.Suggestions.Select(s => new { merchant = s.Merchant, monthlyLimit = s.MonthlyLimit, reason = s.Reason })
            });

            var result = InsightsValidator.Validate(asReply, facts);

            Assert.True(result.IsValid, string.Join("; ", result.Errors));
        }
    }
}
