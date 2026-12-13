using System.Security.Claims;
using BlazorApp.Contracts;
using Microsoft.AspNetCore.Http.HttpResults;

namespace BlazorApp.Api
{
    internal static class TransactionEndpoints
    {
        public static void MapTransactionEndpoints(this RouteGroupBuilder api)
        {
            var transactions = api.MapGroup("/accounts/{accountId:int}/transactions").WithTags("Transactions");

            transactions.MapGet("/", GetTransactions)
                .WithName("GetTransactions")
                .WithSummary("List an account's transactions, newest first (paged; pageSize 1-100)")
                .ProducesProblem(StatusCodes.Status404NotFound);

            // Under the account, not /transactions/..., so it can't clash with /transactions/{transactionId}.
            api.MapGet("/accounts/{accountId:int}/spending/by-month", GetSpendingByMonth)
                .WithTags("Transactions")
                .WithName("GetSpendingByMonth")
                .WithSummary("Total spending per calendar month (1-12) for an account; months with no spending are omitted")
                .ProducesProblem(StatusCodes.Status404NotFound);

            transactions.MapGet("/{transactionId:int}", GetTransaction)
                .WithName("GetTransaction")
                .WithSummary("Get one transaction")
                .ProducesProblem(StatusCodes.Status404NotFound);

            transactions.MapPost("/", AddTransaction)
                .WithName("AddTransaction")
                .WithSummary("Record spending: lowers the balance and counts toward matching budget goals")
                .ProducesProblem(StatusCodes.Status400BadRequest)
                .ProducesProblem(StatusCodes.Status404NotFound);

            transactions.MapPost("/sample", LoadSampleData)
                .WithName("LoadSampleTransactions")
                .WithSummary("Fill an empty account with six months of demo spending (balance unchanged)")
                .ProducesProblem(StatusCodes.Status404NotFound);
        }

        public record SampleDataResult(int Added);

        private static async Task<Results<Ok<PagedResult<TransactionDto>>, ProblemHttpResult>> GetTransactions(
            int accountId, ClaimsPrincipal user, IBankAccountService accounts, ITransactionService transactions,
            int page = 1, int pageSize = 20)
        {
            // Check the account first so a missing or foreign account is a 404, not an empty page.
            if (await accounts.GetAccountAsync(user.UserId(), accountId) is null) return ApiProblems.NotFound("Account not found.");
            return TypedResults.Ok(await transactions.GetPageAsync(user.UserId(), accountId, page, pageSize));
        }

        private static async Task<Results<Ok<IReadOnlyList<MonthlySpendingDto>>, ProblemHttpResult>> GetSpendingByMonth(
            int accountId, ClaimsPrincipal user, IBankAccountService accounts, ITransactionService transactions)
        {
            if (await accounts.GetAccountAsync(user.UserId(), accountId) is null) return ApiProblems.NotFound("Account not found.");
            return TypedResults.Ok(await transactions.GetSpendingByMonthAsync(user.UserId(), accountId));
        }

        private static async Task<Results<Ok<TransactionDto>, ProblemHttpResult>> GetTransaction(
            int accountId, int transactionId, ClaimsPrincipal user, ITransactionService transactions)
        {
            var transaction = await transactions.GetAsync(user.UserId(), accountId, transactionId);
            return transaction is null ? ApiProblems.NotFound("Transaction not found.") : TypedResults.Ok(transaction);
        }

        private static async Task<Results<Created<AddTransactionResult>, ProblemHttpResult>> AddTransaction(
            int accountId, CreateTransactionRequest request, ClaimsPrincipal user, ITransactionService transactions)
        {
            var result = await transactions.AddAsync(user.UserId(), accountId, request);
            return result.Succeeded
                ? TypedResults.Created($"/api/v1/accounts/{accountId}/transactions/{result.Value!.Transaction.TransactionId}", result.Value)
                : ApiProblems.From(result);
        }

        private static async Task<Results<Ok<SampleDataResult>, ProblemHttpResult>> LoadSampleData(
            int accountId, ClaimsPrincipal user, ITransactionService transactions)
        {
            var result = await transactions.LoadSampleDataAsync(user.UserId(), accountId);
            return result.Succeeded ? TypedResults.Ok(new SampleDataResult(result.Value)) : ApiProblems.From(result);
        }
    }
}
