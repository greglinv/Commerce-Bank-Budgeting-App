using System.Security.Claims;
using BlazorApp.Contracts;
using Microsoft.AspNetCore.Http.HttpResults;

namespace BlazorApp.Api
{
    internal static class BudgetGoalEndpoints
    {
        public static void MapBudgetGoalEndpoints(this RouteGroupBuilder api)
        {
            // Goals are created and listed per account; each goal is then addressed by its own ID.
            var accountGoals = api.MapGroup("/accounts/{accountId:int}/budgets").WithTags("Budget goals");

            accountGoals.MapGet("/", GetGoals)
                .WithName("GetBudgetGoals")
                .WithSummary("List an account's budget goals")
                .ProducesProblem(StatusCodes.Status404NotFound);

            accountGoals.MapPost("/", CreateGoal)
                .WithName("CreateBudgetGoal")
                .WithSummary("Create a budget goal; 'spent so far' starts from the account's spending in the date range")
                .ProducesProblem(StatusCodes.Status400BadRequest)
                .ProducesProblem(StatusCodes.Status404NotFound);

            var goals = api.MapGroup("/budgets").WithTags("Budget goals");

            goals.MapGet("/{goalId:int}", GetGoal)
                .WithName("GetBudgetGoal")
                .WithSummary("Get one budget goal")
                .ProducesProblem(StatusCodes.Status404NotFound);

            goals.MapDelete("/{goalId:int}", DeleteGoal)
                .WithName("DeleteBudgetGoal")
                .WithSummary("Delete a budget goal")
                .ProducesProblem(StatusCodes.Status404NotFound);
        }

        private static async Task<Results<Ok<IReadOnlyList<BudgetGoalDto>>, ProblemHttpResult>> GetGoals(
            int accountId, ClaimsPrincipal user, IBankAccountService accounts, IBudgetGoalService goals)
        {
            if (await accounts.GetAccountAsync(user.UserId(), accountId) is null) return ApiProblems.NotFound("Account not found.");
            return TypedResults.Ok(await goals.GetGoalsAsync(user.UserId(), accountId));
        }

        private static async Task<Results<Created<BudgetGoalDto>, ProblemHttpResult>> CreateGoal(
            int accountId, CreateBudgetGoalRequest request, ClaimsPrincipal user, IBudgetGoalService goals)
        {
            var result = await goals.CreateGoalAsync(user.UserId(), accountId, request);
            return result.Succeeded
                ? TypedResults.Created($"/api/v1/budgets/{result.Value!.BudgetPlanId}", result.Value)
                : ApiProblems.From(result);
        }

        private static async Task<Results<Ok<BudgetGoalDto>, ProblemHttpResult>> GetGoal(
            int goalId, ClaimsPrincipal user, IBudgetGoalService goals)
        {
            var goal = await goals.GetGoalAsync(user.UserId(), goalId);
            return goal is null ? ApiProblems.NotFound("Budget goal not found.") : TypedResults.Ok(goal);
        }

        private static async Task<Results<NoContent, ProblemHttpResult>> DeleteGoal(
            int goalId, ClaimsPrincipal user, IBudgetGoalService goals)
        {
            var deleted = await goals.DeleteGoalsAsync(user.UserId(), [goalId]);
            return deleted == 0 ? ApiProblems.NotFound("Budget goal not found.") : TypedResults.NoContent();
        }
    }
}
