using System.Net;
using System.Net.Http.Json;
using BlazorApp.Contracts;

namespace BlazorApp.Client.Services
{
    // ITransactionService for code running in the browser: calls /api/v1/accounts/{id}/transactions.
    // As with HttpBankAccountService, userId isn't sent; the server uses the login cookie.
    public sealed class HttpTransactionService(HttpClient http) : ITransactionService
    {
        // The API's largest page size; GetAllAsync reads the history in pages of this size.
        private const int MaxPageSize = 100;

        private static string BaseUrl(int accountId) => $"api/v1/accounts/{accountId}/transactions";

        public async Task<PagedResult<TransactionDto>> GetPageAsync(int userId, int accountId, int page, int pageSize)
        {
            using var response = await http.GetAsync($"{BaseUrl(accountId)}?page={page}&pageSize={pageSize}");

            // Same as the server service: an account that isn't the user's simply has no transactions.
            if (response.StatusCode == HttpStatusCode.NotFound) return new PagedResult<TransactionDto>([], 0, page, pageSize);

            response.EnsureSuccessStatusCode();
            return await response.Content.ReadFromJsonAsync<PagedResult<TransactionDto>>()
                ?? new PagedResult<TransactionDto>([], 0, page, pageSize);
        }

        public async Task<IReadOnlyList<TransactionDto>> GetAllAsync(int userId, int accountId)
        {
            var all = new List<TransactionDto>();
            for (var page = 1; ; page++)
            {
                var result = await GetPageAsync(userId, accountId, page, MaxPageSize);
                all.AddRange(result.Items);
                if (page >= result.TotalPages) return all;
            }
        }

        public async Task<IReadOnlyList<MonthlySpendingDto>> GetSpendingByMonthAsync(int userId, int accountId) =>
            await ApiResponses.GetOrNullAsync<List<MonthlySpendingDto>>(http, $"api/v1/accounts/{accountId}/spending/by-month") ?? [];

        public Task<TransactionDto?> GetAsync(int userId, int accountId, int transactionId) =>
            ApiResponses.GetOrNullAsync<TransactionDto>(http, $"{BaseUrl(accountId)}/{transactionId}");

        public async Task<ServiceResult<AddTransactionResult>> AddAsync(int userId, int accountId, CreateTransactionRequest request)
        {
            using var response = await http.PostAsJsonAsync(BaseUrl(accountId), request);
            return await ApiResponses.ToResultAsync<AddTransactionResult>(response);
        }

        public async Task<ServiceResult<int>> LoadSampleDataAsync(int userId, int accountId)
        {
            using var response = await http.PostAsync($"{BaseUrl(accountId)}/sample", content: null);
            var result = await ApiResponses.ToResultAsync<SampleDataResult>(response);
            return result.Succeeded
                ? ServiceResult<int>.Success(result.Value!.Added)
                : ServiceResult<int>.Failure(result.Error!, result.ErrorKind);
        }

        // Body of POST .../sample.
        private sealed record SampleDataResult(int Added);
    }
}
