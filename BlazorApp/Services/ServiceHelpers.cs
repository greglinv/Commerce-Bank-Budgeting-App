using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using BlazorApp.Data;
using Microsoft.EntityFrameworkCore;

namespace BlazorApp.Services
{
    internal static class RequestValidation
    {
        // Runs the request's data annotations; returns the first error message, or null if valid.
        public static string? FirstError(object request)
        {
            var results = new List<ValidationResult>();
            return Validator.TryValidateObject(request, new ValidationContext(request), results, validateAllProperties: true)
                ? null
                : results[0].ErrorMessage ?? "The request is not valid.";
        }
    }

    internal static class OwnershipQueries
    {
        public static Task<bool> UserOwnsAccountAsync(this BlazorAppContext context, int userId, int accountId) =>
            context.BankAccount.AnyAsync(a => a.BankAccountId == accountId && a.UserAccountId == userId);
    }

    public static class ClaimsPrincipalExtensions
    {
        // The login cookie stores the user's database ID in the NameIdentifier claim (see Login.razor).
        public static int? GetUserId(this ClaimsPrincipal user) =>
            int.TryParse(user.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var id) ? id : null;
    }
}
