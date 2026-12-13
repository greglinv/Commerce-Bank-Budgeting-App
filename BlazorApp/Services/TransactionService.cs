using System.Data;
using BlazorApp.Contracts;
using BlazorApp.Data;
using BlazorApp.Models;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace BlazorApp.Services
{
    public sealed class TransactionService(IDbContextFactory<BlazorAppContext> dbFactory) : ITransactionService
    {
        private const int MaxPageSize = 100;

        public async Task<PagedResult<TransactionDto>> GetPageAsync(int userId, int accountId, int page, int pageSize)
        {
            page = Math.Max(page, 1);
            pageSize = Math.Clamp(pageSize, 1, MaxPageSize);

            await using var context = await dbFactory.CreateDbContextAsync();
            if (!await context.UserOwnsAccountAsync(userId, accountId))
                return new PagedResult<TransactionDto>([], 0, page, pageSize);

            var query = context.Transaction.Where(t => t.AccountId == accountId);
            var total = await query.CountAsync();
            var items = await query
                .OrderByDescending(t => t.TransactionDate).ThenByDescending(t => t.TransactionId)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(t => new TransactionDto(t.TransactionId, t.AccountId, t.TransactionAmount, t.TransactionDate, t.Merchant))
                .ToListAsync();

            return new PagedResult<TransactionDto>(items, total, page, pageSize);
        }

        public async Task<IReadOnlyList<TransactionDto>> GetAllAsync(int userId, int accountId)
        {
            await using var context = await dbFactory.CreateDbContextAsync();
            if (!await context.UserOwnsAccountAsync(userId, accountId)) return [];

            return await context.Transaction
                .Where(t => t.AccountId == accountId)
                .OrderByDescending(t => t.TransactionDate).ThenByDescending(t => t.TransactionId)
                .Select(t => new TransactionDto(t.TransactionId, t.AccountId, t.TransactionAmount, t.TransactionDate, t.Merchant))
                .ToListAsync();
        }

        public async Task<TransactionDto?> GetAsync(int userId, int accountId, int transactionId)
        {
            await using var context = await dbFactory.CreateDbContextAsync();
            if (!await context.UserOwnsAccountAsync(userId, accountId)) return null;

            return await context.Transaction
                .Where(t => t.TransactionId == transactionId && t.AccountId == accountId)
                .Select(t => new TransactionDto(t.TransactionId, t.AccountId, t.TransactionAmount, t.TransactionDate, t.Merchant))
                .FirstOrDefaultAsync();
        }

        public async Task<ServiceResult<AddTransactionResult>> AddAsync(int userId, int accountId, CreateTransactionRequest request)
        {
            if (RequestValidation.FirstError(request) is { } error) return ServiceResult<AddTransactionResult>.Failure(error);
            if (request.TransactionDate.Date > DateTime.Today) return ServiceResult<AddTransactionResult>.Failure("The date can't be in the future.");

            var merchant = request.Merchant!.Trim();
            var amount = Math.Round(request.Amount!.Value, 2);
            // Dates are stored without a time zone; drop any "local time" marker so the API returns
            // the same value on create as on every later read.
            var date = DateTime.SpecifyKind(request.TransactionDate.Date, DateTimeKind.Unspecified);

            // The stored procedure (see the AddStoredProcedures migration) checks ownership, lowers the balance,
            // inserts the transaction and updates matching budget goals in one database transaction.
            // Doing the balance change in SQL avoids a lost update when two transactions are added at once.
            var transactionId = new SqlParameter("@TransactionId", SqlDbType.Int) { Direction = ParameterDirection.Output };
            var newBalance = new SqlParameter("@NewBalance", SqlDbType.Decimal) { Precision = 18, Scale = 2, Direction = ParameterDirection.Output };
            var accountType = new SqlParameter("@AccountType", SqlDbType.NVarChar, 100) { Direction = ParameterDirection.Output };

            await using var context = await dbFactory.CreateDbContextAsync();
            await context.Database.ExecuteSqlRawAsync(
                "EXEC [dbo].[usp_AddTransaction] @UserAccountId, @AccountId, @Amount, @TransactionDate, @Merchant, " +
                "@TransactionId OUTPUT, @NewBalance OUTPUT, @AccountType OUTPUT",
                new SqlParameter("@UserAccountId", userId),
                new SqlParameter("@AccountId", accountId),
                new SqlParameter("@Amount", SqlDbType.Decimal) { Precision = 18, Scale = 2, Value = amount },
                new SqlParameter("@TransactionDate", SqlDbType.DateTime2) { Value = date },
                new SqlParameter("@Merchant", SqlDbType.NVarChar, 100) { Value = merchant },
                transactionId, newBalance, accountType);

            // NULL means the account doesn't exist or isn't the user's, and nothing was changed.
            if (newBalance.Value is DBNull)
                return ServiceResult<AddTransactionResult>.Failure("That account no longer exists.", ServiceErrorKind.NotFound);

            return ServiceResult<AddTransactionResult>.Success(new AddTransactionResult(
                new TransactionDto((int)transactionId.Value, accountId, amount, date, merchant),
                new BankAccountDto(accountId, (string)accountType.Value, (decimal)newBalance.Value)));
        }

        public async Task<IReadOnlyList<MonthlySpendingDto>> GetSpendingByMonthAsync(int userId, int accountId)
        {
            await using var context = await dbFactory.CreateDbContextAsync();

            // Grouped and summed in the database by a stored procedure (see the AddStoredProcedures migration).
            // The interpolated values are sent as SQL parameters, not pasted into the SQL text.
            return await context.Database
                .SqlQuery<MonthlySpendingDto>($"EXEC [dbo].[usp_GetSpendingByMonth] @UserAccountId = {userId}, @AccountId = {accountId}")
                .ToListAsync();
        }

        // Typical monthly spending used to generate demo data: merchant, min amount, max amount, times per month.
        private static readonly (string Merchant, decimal Min, decimal Max, int PerMonth)[] SampleSpending =
        [
            ("Grocery Store", 35m, 140m, 4),
            ("Gas Station", 30m, 60m, 2),
            ("Restaurant", 15m, 70m, 3),
            ("Coffee Shop", 4m, 9m, 3),
            ("Electric Utility", 80m, 140m, 1),
            ("Streaming Service", 15.99m, 15.99m, 1),
            ("Online Retailer", 20m, 120m, 1),
        ];

        public async Task<ServiceResult<int>> LoadSampleDataAsync(int userId, int accountId)
        {
            await using var context = await dbFactory.CreateDbContextAsync();
            if (!await context.UserOwnsAccountAsync(userId, accountId))
                return ServiceResult<int>.Failure("That account no longer exists.", ServiceErrorKind.NotFound);

            // Only fill empty accounts, so a double click can't duplicate the data.
            if (await context.Transaction.AnyAsync(t => t.AccountId == accountId)) return ServiceResult<int>.Success(0);

            var random = new Random(accountId);
            var today = DateTime.Today;
            var thisMonth = new DateTime(today.Year, today.Month, 1);
            var transactions = new List<Transaction>();

            // The last six months, up to today.
            for (var monthsBack = 5; monthsBack >= 0; monthsBack--)
            {
                var monthStart = thisMonth.AddMonths(-monthsBack);
                var daysAvailable = monthsBack == 0 ? today.Day : DateTime.DaysInMonth(monthStart.Year, monthStart.Month);

                foreach (var (merchant, min, max, perMonth) in SampleSpending)
                {
                    for (var i = 0; i < perMonth; i++)
                    {
                        transactions.Add(new Transaction
                        {
                            AccountId = accountId,
                            Merchant = merchant,
                            TransactionAmount = Math.Round(min + (decimal)random.NextDouble() * (max - min), 2),
                            TransactionDate = monthStart.AddDays(random.Next(daysAvailable))
                        });
                    }
                }
            }

            // Sample data is past history that the current balance already reflects, so the balance is not changed.
            context.Transaction.AddRange(transactions);
            await ApplyToBudgetGoalsAsync(context, accountId, transactions);
            await context.SaveChangesAsync();
            return ServiceResult<int>.Success(transactions.Count);
        }

        // Adds each transaction's amount to the account's budget goals whose date range covers it.
        // Used for sample data; single transactions get the same rule inside usp_AddTransaction.
        private static async Task ApplyToBudgetGoalsAsync(BlazorAppContext context, int accountId, IReadOnlyCollection<Transaction> transactions)
        {
            var goals = await context.BudgetPlan.Where(g => g.AccountId == accountId).ToListAsync();
            foreach (var goal in goals)
            {
                goal.BudgetExpenditures += transactions
                    .Where(t => t.TransactionDate >= goal.StartDate && t.TransactionDate <= goal.EndDate)
                    .Sum(t => t.TransactionAmount);
            }
        }
    }
}
