using BlazorApp.Contracts;

namespace BlazorApp.Client.Services
{
    // IBudgetInsightsService for code running in the browser: calls GET /api/v1/accounts/{id}/insights.
    // userId isn't sent; the server uses the login cookie.
    public sealed class HttpBudgetInsightsService(HttpClient http) : IBudgetInsightsService
    {
        public async Task<ServiceResult<BudgetInsightsDto>> GetInsightsAsync(int userId, int accountId, CancellationToken cancellationToken = default)
        {
            using var response = await http.GetAsync($"api/v1/accounts/{accountId}/insights", cancellationToken);
            return await ApiResponses.ToResultAsync<BudgetInsightsDto>(response);
        }
    }
}
