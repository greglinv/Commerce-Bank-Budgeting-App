using System.Net.Http.Json;
using BlazorApp.Contracts;

namespace BlazorApp.Client.Services
{
    // IBankAccountService for code running in the browser: calls /api/v1/accounts.
    // The userId parameters are part of the shared interface but aren't sent: the server takes the
    // user from the login cookie and enforces ownership itself, so the browser can't ask for anyone else's data.
    public sealed class HttpBankAccountService(HttpClient http) : IBankAccountService
    {
        public async Task<IReadOnlyList<BankAccountDto>> GetAccountsAsync(int userId) =>
            await http.GetFromJsonAsync<List<BankAccountDto>>("api/v1/accounts") ?? [];

        public Task<BankAccountDto?> GetAccountAsync(int userId, int accountId) =>
            ApiResponses.GetOrNullAsync<BankAccountDto>(http, $"api/v1/accounts/{accountId}");

        public async Task<ServiceResult<BankAccountDto>> CreateAccountAsync(int userId, CreateBankAccountRequest request)
        {
            using var response = await http.PostAsJsonAsync("api/v1/accounts", request);
            return await ApiResponses.ToResultAsync<BankAccountDto>(response);
        }
    }
}
