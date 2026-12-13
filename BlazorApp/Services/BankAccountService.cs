using BlazorApp.Contracts;
using BlazorApp.Data;
using BlazorApp.Models;
using Microsoft.EntityFrameworkCore;

namespace BlazorApp.Services
{
    public sealed class BankAccountService(IDbContextFactory<BlazorAppContext> dbFactory) : IBankAccountService
    {
        public async Task<IReadOnlyList<BankAccountDto>> GetAccountsAsync(int userId)
        {
            await using var context = await dbFactory.CreateDbContextAsync();
            return await context.BankAccount
                .Where(a => a.UserAccountId == userId)
                .OrderBy(a => a.BankAccountId)
                .Select(a => new BankAccountDto(a.BankAccountId, a.AccountType, a.AccountBalance))
                .ToListAsync();
        }

        public async Task<BankAccountDto?> GetAccountAsync(int userId, int accountId)
        {
            await using var context = await dbFactory.CreateDbContextAsync();
            return await context.BankAccount
                .Where(a => a.BankAccountId == accountId && a.UserAccountId == userId)
                .Select(a => new BankAccountDto(a.BankAccountId, a.AccountType, a.AccountBalance))
                .FirstOrDefaultAsync();
        }

        public async Task<ServiceResult<BankAccountDto>> CreateAccountAsync(int userId, CreateBankAccountRequest request)
        {
            if (RequestValidation.FirstError(request) is { } error) return ServiceResult<BankAccountDto>.Failure(error);
            if (!CreateBankAccountRequest.AccountTypes.Contains(request.AccountType))
                return ServiceResult<BankAccountDto>.Failure("Choose Checking, Savings or Loan.");

            await using var context = await dbFactory.CreateDbContextAsync();
            var account = new BankAccount
            {
                UserAccountId = userId,
                AccountType = request.AccountType,
                AccountBalance = Math.Round(request.InitialBalance, 2)
            };
            context.BankAccount.Add(account);
            await context.SaveChangesAsync();

            return ServiceResult<BankAccountDto>.Success(new BankAccountDto(account.BankAccountId, account.AccountType, account.AccountBalance));
        }
    }
}
