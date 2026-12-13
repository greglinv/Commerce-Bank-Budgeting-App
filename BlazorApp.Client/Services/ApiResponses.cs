using System.Net;
using System.Net.Http.Json;
using BlazorApp.Contracts;

namespace BlazorApp.Client.Services
{
    // Turns REST API responses back into the ServiceResult values the pages already understand.
    internal static class ApiResponses
    {
        // The API reports errors as RFC 9457 problem details; only the fields the client needs.
        private sealed record ProblemDetails(string? Title, string? Detail, int? Status);

        public static async Task<ServiceResult<T>> ToResultAsync<T>(HttpResponseMessage response)
        {
            if (response.IsSuccessStatusCode)
            {
                var value = await response.Content.ReadFromJsonAsync<T>();
                return value is null
                    ? ServiceResult<T>.Failure("The server returned an empty response.")
                    : ServiceResult<T>.Success(value);
            }

            var (message, kind) = await ReadErrorAsync(response);
            return ServiceResult<T>.Failure(message, kind);
        }

        private static async Task<(string Message, ServiceErrorKind Kind)> ReadErrorAsync(HttpResponseMessage response)
        {
            if (response.StatusCode == HttpStatusCode.Unauthorized)
                return ("Your session has expired. Log in again.", ServiceErrorKind.Validation);

            ProblemDetails? problem = null;
            try
            {
                problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
            }
            catch (Exception ex) when (ex is System.Text.Json.JsonException or NotSupportedException)
            {
                // Not a problem details body (e.g. an HTML error page); fall back to a generic message.
            }

            var kind = response.StatusCode switch
            {
                HttpStatusCode.NotFound => ServiceErrorKind.NotFound,
                HttpStatusCode.Conflict => ServiceErrorKind.Conflict,
                _ => ServiceErrorKind.Validation
            };
            var message = problem?.Detail ?? problem?.Title ?? $"The request failed ({(int)response.StatusCode}). Try again.";
            return (message, kind);
        }

        // For lookups whose interface returns null when the item doesn't exist or isn't the user's.
        public static async Task<T?> GetOrNullAsync<T>(HttpClient http, string url) where T : class
        {
            using var response = await http.GetAsync(url);
            if (response.StatusCode == HttpStatusCode.NotFound) return null;
            response.EnsureSuccessStatusCode();
            return await response.Content.ReadFromJsonAsync<T>();
        }
    }
}
