namespace BlazorApp.Contracts
{
    // Service interfaces: the boundary between the UI and the data layer.
    // Every method that touches a user's data takes the signed-in user's ID and only
    // returns or changes that user's records, so ownership is enforced in one place.

    public interface IUserAccountService
    {
        Task<ServiceResult> RegisterAsync(SignupRequest request);

        // Returns null when the email doesn't exist or the password is wrong (callers shouldn't reveal which).
        Task<AuthenticatedUser?> ValidateCredentialsAsync(string email, string password);

        Task<UserProfileDto?> GetProfileAsync(int userId);

        Task<ServiceResult> UpdateProfileAsync(int userId, UpdateProfileRequest request);
    }

    public interface IBankAccountService
    {
        Task<IReadOnlyList<BankAccountDto>> GetAccountsAsync(int userId);

        // Null if the account doesn't exist or belongs to someone else.
        Task<BankAccountDto?> GetAccountAsync(int userId, int accountId);

        Task<ServiceResult<BankAccountDto>> CreateAccountAsync(int userId, CreateBankAccountRequest request);
    }

    public interface ITransactionService
    {
        // Newest first. page is 1-based.
        Task<PagedResult<TransactionDto>> GetPageAsync(int userId, int accountId, int page, int pageSize);

        // Newest first. Used for charts and summaries.
        Task<IReadOnlyList<TransactionDto>> GetAllAsync(int userId, int accountId);

        // Spending totals per calendar month, for the Dashboard chart. Months with no spending are left out;
        // an account that isn't the user's returns an empty list.
        Task<IReadOnlyList<MonthlySpendingDto>> GetSpendingByMonthAsync(int userId, int accountId);

        // Null if the transaction doesn't exist or isn't in one of the user's accounts.
        Task<TransactionDto?> GetAsync(int userId, int accountId, int transactionId);

        // Records spending: lowers the account balance and counts toward any budget goal covering the date.
        // Returns the new transaction and the account with its new balance.
        Task<ServiceResult<AddTransactionResult>> AddAsync(int userId, int accountId, CreateTransactionRequest request);

        // Fills an empty account with six months of demo spending. Returns how many transactions were added
        // (0 if the account already had transactions). The balance is not changed.
        Task<ServiceResult<int>> LoadSampleDataAsync(int userId, int accountId);
    }

    public interface IBudgetGoalService
    {
        Task<IReadOnlyList<BudgetGoalDto>> GetGoalsAsync(int userId, int accountId);

        // Null if the goal doesn't exist or isn't on one of the user's accounts.
        Task<BudgetGoalDto?> GetGoalAsync(int userId, int goalId);

        // "Spent so far" starts as the account's spending already inside the goal's date range.
        Task<ServiceResult<BudgetGoalDto>> CreateGoalAsync(int userId, int accountId, CreateBudgetGoalRequest request);

        // Deletes the given goals that belong to the user; returns how many were deleted.
        Task<int> DeleteGoalsAsync(int userId, IReadOnlyCollection<int> goalIds);
    }
}
