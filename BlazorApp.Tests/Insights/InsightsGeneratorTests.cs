using BlazorApp.Contracts;
using BlazorApp.Services.Insights;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using static BlazorApp.Tests.Insights.TestFacts;

namespace BlazorApp.Tests.Insights
{
    // The model is replaced by FakeChatClient, so these tests cover everything around it:
    // the on/off switch, retry with feedback, timeouts, outages and the rule-based fallback.
    public class InsightsGeneratorTests
    {
        private static InsightsGenerator CreateGenerator(FakeChatClient chat, bool enabled = true, int timeoutSeconds = 30) =>
            new(chat, Options.Create(new OllamaOptions { Enabled = enabled, Model = "test-model", TimeoutSeconds = timeoutSeconds }),
                NullLogger<InsightsGenerator>.Instance);

        [Fact]
        public async Task Uses_the_model_answer_when_it_passes_validation()
        {
            var chat = new FakeChatClient(ValidReply);

            var insights = await CreateGenerator(chat).GenerateAsync(Typical());

            Assert.Equal(InsightSources.Ai, insights.Source);
            Assert.Equal("test-model", insights.Model);
            Assert.Null(insights.Notice);
            Assert.Equal(1, chat.Calls);
        }

        [Fact]
        public async Task Asks_for_structured_json_with_a_low_temperature()
        {
            var chat = new FakeChatClient(ValidReply);

            await CreateGenerator(chat).GenerateAsync(Typical());

            var options = chat.LastOptions!;
            Assert.IsType<ChatResponseFormatJson>(options.ResponseFormat);
            Assert.NotNull(((ChatResponseFormatJson)options.ResponseFormat!).Schema);
            Assert.True(options.Temperature <= 0.2f);
            Assert.Equal("test-model", options.ModelId);
        }

        [Fact]
        public async Task Sends_the_account_data_inside_a_delimited_data_block()
        {
            var chat = new FakeChatClient(ValidReply);

            await CreateGenerator(chat).GenerateAsync(Typical());

            var userMessage = chat.LastMessages!.Single(m => m.Role == ChatRole.User).Text;
            Assert.Contains("<data>", userMessage);
            Assert.Contains("$4,964.56", userMessage);
            Assert.Contains("Grocery Store", userMessage);
        }

        [Fact]
        public async Task Retries_once_with_the_validation_errors_and_uses_the_corrected_answer()
        {
            var hallucinated = Reply(observations: ["You could save $500.00 a month."]);
            var chat = new FakeChatClient(hallucinated, ValidReply);

            var insights = await CreateGenerator(chat).GenerateAsync(Typical());

            Assert.Equal(InsightSources.Ai, insights.Source);
            Assert.Equal(2, chat.Calls);
            // The retry shows the model its rejected answer and why it was rejected.
            var correction = chat.LastMessages!.Last();
            Assert.Equal(ChatRole.User, correction.Role);
            Assert.Contains("$500.00 does not appear in the data", correction.Text);
            Assert.Contains(chat.LastMessages!, m => m.Role == ChatRole.Assistant && m.Text == hallucinated);
        }

        [Fact]
        public async Task Falls_back_to_rules_when_both_attempts_fail_validation()
        {
            var chat = new FakeChatClient("not json", "still not json");

            var insights = await CreateGenerator(chat).GenerateAsync(Typical());

            Assert.Equal(InsightSources.Rules, insights.Source);
            Assert.Contains("didn't pass", insights.Notice);
            Assert.Equal(InsightsGenerator.MaxAttempts, chat.Calls);
            Assert.StartsWith("You spent $4,964.56", insights.Summary);
        }

        [Fact]
        public async Task Does_not_call_the_model_when_ai_is_turned_off()
        {
            var chat = new FakeChatClient(ValidReply);

            var insights = await CreateGenerator(chat, enabled: false).GenerateAsync(Typical());

            Assert.Equal(InsightSources.Rules, insights.Source);
            Assert.Contains("turned off", insights.Notice);
            Assert.Equal(0, chat.Calls);
        }

        [Fact]
        public async Task Does_not_call_the_model_when_there_is_no_spending()
        {
            var chat = new FakeChatClient(ValidReply);

            var insights = await CreateGenerator(chat).GenerateAsync(NoSpending());

            Assert.Equal(InsightSources.Rules, insights.Source);
            Assert.Null(insights.Notice);
            Assert.Equal(0, chat.Calls);
        }

        [Fact]
        public async Task Falls_back_to_rules_when_ollama_is_unreachable()
        {
            var chat = new FakeChatClient { Failure = new HttpRequestException("Connection refused") };

            var insights = await CreateGenerator(chat).GenerateAsync(Typical());

            Assert.Equal(InsightSources.Rules, insights.Source);
            Assert.Contains("isn't available", insights.Notice);
        }

        [Fact]
        public async Task Falls_back_to_rules_when_the_model_is_too_slow()
        {
            var chat = new FakeChatClient(ValidReply) { Delay = TimeSpan.FromSeconds(10) };

            var insights = await CreateGenerator(chat, timeoutSeconds: 1).GenerateAsync(Typical());

            Assert.Equal(InsightSources.Rules, insights.Source);
            Assert.Contains("took too long", insights.Notice);
        }

        [Fact]
        public async Task Stops_when_the_caller_cancels()
        {
            var chat = new FakeChatClient(ValidReply) { Delay = TimeSpan.FromSeconds(10) };
            using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => CreateGenerator(chat).GenerateAsync(Typical(), cancellation.Token));
        }

        // Returns canned replies in order, and records what it was sent.
        private sealed class FakeChatClient(params string[] replies) : IChatClient
        {
            private readonly Queue<string> replies = new(replies);

            public int Calls { get; private set; }
            public List<ChatMessage>? LastMessages { get; private set; }
            public ChatOptions? LastOptions { get; private set; }
            public Exception? Failure { get; init; }
            public TimeSpan Delay { get; init; }

            public async Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
            {
                Calls++;
                LastMessages = messages.ToList();
                LastOptions = options;
                if (Delay > TimeSpan.Zero) await Task.Delay(Delay, cancellationToken);
                if (Failure is not null) throw Failure;
                return new ChatResponse(new ChatMessage(ChatRole.Assistant, replies.Dequeue()));
            }

            public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) =>
                throw new NotSupportedException();

            public object? GetService(Type serviceType, object? serviceKey = null) => null;

            public void Dispose() { }
        }
    }
}
