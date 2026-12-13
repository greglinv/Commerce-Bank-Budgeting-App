using System.Security.Claims;
using BlazorApp.Contracts;
using Microsoft.AspNetCore.Http.HttpResults;

namespace BlazorApp.Api
{
    internal static class AccountEndpoints
    {
        public static void MapAccountEndpoints(this RouteGroupBuilder api)
        {
            var accounts = api.MapGroup("/accounts").WithTags("Accounts");

            accounts.MapGet("/", GetAccounts)
                .WithName("GetAccounts")
                .WithSummary("List the signed-in user's bank accounts");

            accounts.MapGet("/{accountId:int}", GetAccount)
                .WithName("GetAccount")
                .WithSummary("Get one of the signed-in user's bank accounts")
                .ProducesProblem(StatusCodes.Status404NotFound);

            accounts.MapPost("/", CreateAccount)
                .WithName("CreateAccount")
                .WithSummary("Open a bank account (Checking, Savings or Loan) with a starting balance")
                .ProducesProblem(StatusCodes.Status400BadRequest);
        }

        private static async Task<Ok<IReadOnlyList<BankAccountDto>>> GetAccounts(ClaimsPrincipal user, IBankAccountService accounts) =>
            TypedResults.Ok(await accounts.GetAccountsAsync(user.UserId()));

        private static async Task<Results<Ok<BankAccountDto>, ProblemHttpResult>> GetAccount(
            int accountId, ClaimsPrincipal user, IBankAccountService accounts)
        {
            var account = await accounts.GetAccountAsync(user.UserId(), accountId);
            return account is null ? ApiProblems.NotFound("Account not found.") : TypedResults.Ok(account);
        }

        private static async Task<Results<Created<BankAccountDto>, ProblemHttpResult>> CreateAccount(
            CreateBankAccountRequest request, ClaimsPrincipal user, IBankAccountService accounts)
        {
            var result = await accounts.CreateAccountAsync(user.UserId(), request);
            return result.Succeeded
                ? TypedResults.Created($"/api/v1/accounts/{result.Value!.BankAccountId}", result.Value)
                : ApiProblems.From(result);
        }
    }
}
