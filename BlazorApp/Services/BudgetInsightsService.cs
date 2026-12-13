using BlazorApp.Contracts;
using BlazorApp.Data;
using BlazorApp.Services.Insights;
using Microsoft.EntityFrameworkCore;

namespace BlazorApp.Services
{
    // Gathers an account's recent spending into SpendingFacts and hands them to InsightsGenerator.
    // Only aggregates (monthly totals, top merchants, goal progress) are used, never raw transaction lists:
    // that keeps the prompt small and sends the model no more personal data than it needs.
    public sealed class BudgetInsightsService(IDbContextFactory<BlazorAppContext> dbFactory, InsightsGenerator generator) : IBudgetInsightsService
    {
        private const int WindowMonths = 6;
        private const int TopMerchantCount = 5;
        private const int MaxGoals = 5;

        public async Task<ServiceResult<BudgetInsightsDto>> GetInsightsAsync(int userId, int accountId, CancellationToken cancellationToken = default)
        {
            var facts = await GetFactsAsync(userId, accountId, cancellationToken);
            if (facts is null) return ServiceResult<BudgetInsightsDto>.Failure("That account no longer exists.", ServiceErrorKind.NotFound);

            return ServiceResult<BudgetInsightsDto>.Success(await generator.GenerateAsync(facts, cancellationToken));
        }

        private async Task<SpendingFacts?> GetFactsAsync(int userId, int accountId, CancellationToken cancellationToken)
        {
            await using var context = await dbFactory.CreateDbContextAsync(cancellationToken);

            var account = await context.BankAccount
                .Where(a => a.BankAccountId == accountId && a.UserAccountId == userId)
                .Select(a => new { a.AccountType, a.AccountBalance })
                .FirstOrDefaultAsync(cancellationToken);
            if (account is null) return null;

            var thisMonth = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
            var windowStart = thisMonth.AddMonths(-(WindowMonths - 1));
            var inWindow = context.Transaction.Where(t => t.AccountId == accountId && t.TransactionDate >= windowStart);

            var monthTotals = await inWindow
                .GroupBy(t => new { t.TransactionDate.Year, t.TransactionDate.Month })
                .Select(g => new { g.Key.Year, g.Key.Month, Total = g.Sum(t => t.TransactionAmount) })
                .ToListAsync(cancellationToken);

            // Every month in the window, with $0 for months without spending, starting at the first month that has any.
            var months = Enumerable.Range(0, WindowMonths)
                .Select(i => windowStart.AddMonths(i))
                .Select(m => new MonthTotal(m.Year, m.Month,
                    monthTotals.FirstOrDefault(t => t.Year == m.Year && t.Month == m.Month)?.Total ?? 0))
                .SkipWhile(m => m.Total == 0)
                .ToList();
            if (months.Count == 0) months.Add(new MonthTotal(thisMonth.Year, thisMonth.Month, 0));

            var totalSpent = months.Sum(m => m.Total);
            var merchants = await inWindow
                .GroupBy(t => t.Merchant ?? "Unknown")
                .Select(g => new { Merchant = g.Key, Total = g.Sum(t => t.TransactionAmount), Count = g.Count() })
                .OrderByDescending(m => m.Total)
                .Take(TopMerchantCount)
                .ToListAsync(cancellationToken);

            var goals = await context.BudgetPlan
                .Where(g => g.AccountId == accountId && g.EndDate >= windowStart)
                .OrderByDescending(g => g.EndDate)
                .Take(MaxGoals)
                .Select(g => new GoalProgress(g.BudgetName, g.BudgetAmount, g.BudgetExpenditures, g.StartDate, g.EndDate))
                .ToListAsync(cancellationToken);

            return new SpendingFacts(
                account.AccountType,
                account.AccountBalance,
                months,
                merchants.Select(m => new MerchantTotal(
                    m.Merchant,
                    m.Total,
                    Math.Round(m.Total / months.Count, 2),
                    m.Count,
                    totalSpent > 0 ? (int)Math.Round(m.Total / totalSpent * 100, MidpointRounding.AwayFromZero) : 0)).ToList(),
                goals);
        }
    }
}
