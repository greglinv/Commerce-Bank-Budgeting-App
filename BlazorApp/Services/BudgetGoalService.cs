using BlazorApp.Contracts;
using BlazorApp.Data;
using BlazorApp.Models;
using Microsoft.EntityFrameworkCore;

namespace BlazorApp.Services
{
    public sealed class BudgetGoalService(IDbContextFactory<BlazorAppContext> dbFactory) : IBudgetGoalService
    {
        public async Task<IReadOnlyList<BudgetGoalDto>> GetGoalsAsync(int userId, int accountId)
        {
            await using var context = await dbFactory.CreateDbContextAsync();
            if (!await context.UserOwnsAccountAsync(userId, accountId)) return [];

            return await context.BudgetPlan
                .Where(g => g.AccountId == accountId)
                .OrderBy(g => g.BudgetPlanId)
                .Select(g => new BudgetGoalDto(g.BudgetPlanId, g.AccountId, g.BudgetName, g.BudgetAmount, g.BudgetExpenditures, g.StartDate, g.EndDate))
                .ToListAsync();
        }

        public async Task<BudgetGoalDto?> GetGoalAsync(int userId, int goalId)
        {
            await using var context = await dbFactory.CreateDbContextAsync();
            var ownedAccountIds = context.BankAccount.Where(a => a.UserAccountId == userId).Select(a => a.BankAccountId);
            return await context.BudgetPlan
                .Where(g => g.BudgetPlanId == goalId && ownedAccountIds.Contains(g.AccountId))
                .Select(g => new BudgetGoalDto(g.BudgetPlanId, g.AccountId, g.BudgetName, g.BudgetAmount, g.BudgetExpenditures, g.StartDate, g.EndDate))
                .FirstOrDefaultAsync();
        }

        public async Task<ServiceResult<BudgetGoalDto>> CreateGoalAsync(int userId, int accountId, CreateBudgetGoalRequest request)
        {
            if (RequestValidation.FirstError(request) is { } error) return ServiceResult<BudgetGoalDto>.Failure(error);
            if (request.EndDate.Date < request.StartDate.Date)
                return ServiceResult<BudgetGoalDto>.Failure("The end date must be on or after the start date.");

            await using var context = await dbFactory.CreateDbContextAsync();
            if (!await context.UserOwnsAccountAsync(userId, accountId))
                return ServiceResult<BudgetGoalDto>.Failure("Select one of your accounts first.", ServiceErrorKind.NotFound);

            var start = request.StartDate.Date;
            var end = request.EndDate.Date;

            // Count this account's spending already inside the goal's date range.
            var spentSoFar = await context.Transaction
                .Where(t => t.AccountId == accountId && t.TransactionDate >= start && t.TransactionDate <= end)
                .SumAsync(t => t.TransactionAmount);

            var goal = new BudgetPlan
            {
                AccountId = accountId,
                BudgetName = request.BudgetName!.Trim(),
                BudgetAmount = Math.Round(request.BudgetAmount, 2),
                BudgetExpenditures = spentSoFar,
                StartDate = start,
                EndDate = end
            };
            context.BudgetPlan.Add(goal);
            await context.SaveChangesAsync();

            return ServiceResult<BudgetGoalDto>.Success(new BudgetGoalDto(
                goal.BudgetPlanId, goal.AccountId, goal.BudgetName, goal.BudgetAmount, goal.BudgetExpenditures, goal.StartDate, goal.EndDate));
        }

        public async Task<int> DeleteGoalsAsync(int userId, IReadOnlyCollection<int> goalIds)
        {
            if (goalIds.Count == 0) return 0;

            await using var context = await dbFactory.CreateDbContextAsync();
            var ownedAccountIds = context.BankAccount.Where(a => a.UserAccountId == userId).Select(a => a.BankAccountId);
            var goals = await context.BudgetPlan
                .Where(g => goalIds.Contains(g.BudgetPlanId) && ownedAccountIds.Contains(g.AccountId))
                .ToListAsync();

            context.BudgetPlan.RemoveRange(goals);
            await context.SaveChangesAsync();
            return goals.Count;
        }
    }
}
