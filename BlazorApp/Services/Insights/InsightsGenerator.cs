using System.Diagnostics;
using BlazorApp.Contracts;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Options;

namespace BlazorApp.Services.Insights
{
    // "Ollama" configuration section. AI is off unless Enabled is true (appsettings.Development.json turns it on
    // locally; Azure has no Ollama server, so it stays off there and rule-based insights are shown).
    public sealed class OllamaOptions
    {
        public const string Section = "Ollama";

        public bool Enabled { get; set; }
        public string Url { get; set; } = "http://localhost:11434";
        public string Model { get; set; } = "llama3.2";

        // Covers loading the model into memory on the first call, which can take a minute for large models.
        public int TimeoutSeconds { get; set; } = 120;
    }

    // Turns an account's facts into insights. The model's reply is never shown as-is: it must pass
    // InsightsValidator. A failed reply gets one retry with the validation errors; after that, or if the
    // model is off, slow or unreachable, the insights are calculated by RuleBasedInsights instead.
    public sealed class InsightsGenerator(IChatClient chatClient, IOptions<OllamaOptions> options, ILogger<InsightsGenerator> logger)
    {
        public const int MaxAttempts = 2;

        public async Task<BudgetInsightsDto> GenerateAsync(SpendingFacts facts, CancellationToken cancellationToken = default)
        {
            var settings = options.Value;

            if (!facts.HasSpending) return FromRules(facts, notice: null);
            if (!settings.Enabled)
                return FromRules(facts, "AI insights are turned off on this server, so these were calculated directly from your data.");

            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(settings.TimeoutSeconds));

            var messages = new List<ChatMessage>
            {
                new(ChatRole.System, InsightsPrompt.System),
                new(ChatRole.User, InsightsPrompt.BuildUserMessage(facts))
            };
            var chatOptions = new ChatOptions
            {
                ModelId = settings.Model,
                Temperature = 0.2f, // Low: consistent, factual wording rather than creative writing.
                Seed = 42,          // Same data and prompt give the same answer, which makes behaviour repeatable.
                ResponseFormat = ChatResponseFormat.ForJsonSchema(InsightsPrompt.ResponseSchema, "spending_insights")
            };

            var stopwatch = Stopwatch.StartNew();
            try
            {
                for (var attempt = 1; attempt <= MaxAttempts; attempt++)
                {
                    var response = await chatClient.GetResponseAsync(messages, chatOptions, timeout.Token);
                    var reply = response.Text;
                    var result = InsightsValidator.Validate(reply, facts);

                    if (result.IsValid)
                    {
                        logger.LogInformation("AI insights accepted: prompt {PromptVersion}, model {Model}, attempt {Attempt}, {ElapsedMs} ms",
                            InsightsPrompt.Version, settings.Model, attempt, stopwatch.ElapsedMilliseconds);
                        var insights = result.Insights!;
                        return new BudgetInsightsDto(InsightSources.Ai, settings.Model, insights.Summary, insights.Observations,
                            insights.Suggestions, Notice: null, DateTime.Now);
                    }

                    logger.LogWarning("AI insights rejected: prompt {PromptVersion}, model {Model}, attempt {Attempt}, errors: {Errors}",
                        InsightsPrompt.Version, settings.Model, attempt, string.Join(" | ", result.Errors));

                    // Show the model its own answer and what was wrong with it, then ask again.
                    messages.Add(new ChatMessage(ChatRole.Assistant, reply));
                    messages.Add(new ChatMessage(ChatRole.User, InsightsPrompt.BuildCorrectionMessage(result.Errors)));
                }

                return FromRules(facts, "The AI's answer didn't pass our accuracy checks, so these were calculated directly from your data.");
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                logger.LogWarning("AI insights timed out after {TimeoutSeconds} s (model {Model})", settings.TimeoutSeconds, settings.Model);
                return FromRules(facts, "The AI took too long to respond, so these were calculated directly from your data.");
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "AI insights unavailable (model {Model} at {Url})", settings.Model, settings.Url);
                return FromRules(facts, "The AI service isn't available right now, so these were calculated directly from your data.");
            }
        }

        private static BudgetInsightsDto FromRules(SpendingFacts facts, string? notice)
        {
            var insights = RuleBasedInsights.Build(facts);
            return new BudgetInsightsDto(InsightSources.Rules, Model: null, insights.Summary, insights.Observations,
                insights.Suggestions, notice, DateTime.Now);
        }
    }
}
