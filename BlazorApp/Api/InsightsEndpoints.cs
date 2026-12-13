using System.Security.Claims;
using BlazorApp.Contracts;
using Microsoft.AspNetCore.Http.HttpResults;

namespace BlazorApp.Api
{
    internal static class InsightsEndpoints
    {
        // Rate-limit policy name (see Program.cs): model calls are slow and use a lot of CPU/GPU.
        public const string RateLimitPolicy = "insights";

        public static void MapInsightsEndpoints(this RouteGroupBuilder api)
        {
            api.MapGet("/accounts/{accountId:int}/insights", GetInsights)
                .WithTags("Insights")
                .WithName("GetSpendingInsights")
                .WithSummary("Spending insights for an account: written by the local AI model and validated against the " +
                             "account's data, or calculated by rules when AI is off or its answer is rejected")
                .RequireRateLimiting(RateLimitPolicy)
                .ProducesProblem(StatusCodes.Status404NotFound)
                .ProducesProblem(StatusCodes.Status429TooManyRequests);
        }

        private static async Task<Results<Ok<BudgetInsightsDto>, ProblemHttpResult>> GetInsights(
            int accountId, ClaimsPrincipal user, IBudgetInsightsService insights, CancellationToken cancellationToken)
        {
            // cancellationToken is the request's: if the user leaves the page, the model call is cancelled too.
            var result = await insights.GetInsightsAsync(user.UserId(), accountId, cancellationToken);
            return result.Succeeded ? TypedResults.Ok(result.Value!) : ApiProblems.From(result);
        }
    }
}
