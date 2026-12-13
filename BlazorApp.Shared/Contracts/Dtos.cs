namespace BlazorApp.Contracts
{
    // Data transfer objects: the shapes the UI (and later, a REST API) works with.
    // They deliberately leave out anything the UI must never see, such as password hashes,
    // so EF Core entities from BlazorApp.Models never leave the service layer.

    public record UserProfileDto(int UserAccountId, string Email, string FirstName, string LastName, DateTime CreationDate);

    // Returned by a successful credential check; just enough to build the login cookie.
    public record AuthenticatedUser(int UserAccountId, string Email, string FirstName);

    public record BankAccountDto(int BankAccountId, string AccountType, decimal AccountBalance);

    public record TransactionDto(int TransactionId, int AccountId, decimal TransactionAmount, DateTime TransactionDate, string? Merchant);

    // Total spending in one calendar month (1 = January), across all years.
    public record MonthlySpendingDto(int Month, decimal Total);

    // Result of recording a transaction: the new transaction and the account with its updated balance.
    public record AddTransactionResult(TransactionDto Transaction, BankAccountDto Account);

    public record BudgetGoalDto(
        int BudgetPlanId,
        int AccountId,
        string BudgetName,
        decimal BudgetAmount,
        decimal BudgetExpenditures,
        DateTime StartDate,
        DateTime EndDate);

    public record PagedResult<T>(IReadOnlyList<T> Items, int TotalCount, int Page, int PageSize)
    {
        public int TotalPages => PageSize <= 0 ? 0 : (int)Math.Ceiling(TotalCount / (double)PageSize);
    }
}
