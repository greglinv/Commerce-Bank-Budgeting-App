using BlazorApp.Contracts;
using BlazorApp.Data;
using BlazorApp.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace BlazorApp.Services
{
    public sealed class UserAccountService(
        IDbContextFactory<BlazorAppContext> dbFactory,
        IPasswordHasher<UserAccount> passwordHasher) : IUserAccountService
    {
        public async Task<ServiceResult> RegisterAsync(SignupRequest request)
        {
            if (RequestValidation.FirstError(request) is { } error) return ServiceResult.Failure(error);

            var email = request.Email!.Trim();
            await using var context = await dbFactory.CreateDbContextAsync();

            if (await context.UserAccount.AnyAsync(u => u.Email == email))
                return ServiceResult.Failure("An account with that email already exists.", ServiceErrorKind.Conflict);

            var user = new UserAccount
            {
                Email = email,
                FirstName = request.FirstName!.Trim(),
                LastName = request.LastName!.Trim(),
                CreationDate = DateTime.Now
            };
            // PasswordHasher produces a salted PBKDF2 hash; the plain password is never stored.
            user.PasswordHash = passwordHasher.HashPassword(user, request.Password!);

            context.UserAccount.Add(user);
            await context.SaveChangesAsync();
            return ServiceResult.Success();
        }

        public async Task<AuthenticatedUser?> ValidateCredentialsAsync(string email, string password)
        {
            if (string.IsNullOrWhiteSpace(email) || string.IsNullOrEmpty(password)) return null;

            await using var context = await dbFactory.CreateDbContextAsync();
            var user = await context.UserAccount.AsNoTracking().FirstOrDefaultAsync(u => u.Email == email.Trim());
            if (user == null) return null;

            var result = passwordHasher.VerifyHashedPassword(user, user.PasswordHash, password);
            return result == PasswordVerificationResult.Failed
                ? null
                : new AuthenticatedUser(user.UserAccountId, user.Email, user.FirstName);
        }

        public async Task<UserProfileDto?> GetProfileAsync(int userId)
        {
            await using var context = await dbFactory.CreateDbContextAsync();
            return await context.UserAccount
                .Where(u => u.UserAccountId == userId)
                .Select(u => new UserProfileDto(u.UserAccountId, u.Email, u.FirstName, u.LastName, u.CreationDate))
                .FirstOrDefaultAsync();
        }

        public async Task<ServiceResult> UpdateProfileAsync(int userId, UpdateProfileRequest request)
        {
            if (RequestValidation.FirstError(request) is { } error) return ServiceResult.Failure(error);

            var email = request.Email!.Trim();
            await using var context = await dbFactory.CreateDbContextAsync();

            var user = await context.UserAccount.FindAsync(userId);
            if (user == null) return ServiceResult.Failure("Your account could not be found.", ServiceErrorKind.NotFound);

            if (await context.UserAccount.AnyAsync(u => u.Email == email && u.UserAccountId != userId))
                return ServiceResult.Failure("Another account already uses that email.", ServiceErrorKind.Conflict);

            // Only these fields can change here (no overposting of IDs, dates or the password hash).
            user.Email = email;
            user.FirstName = request.FirstName!.Trim();
            user.LastName = request.LastName!.Trim();
            await context.SaveChangesAsync();
            return ServiceResult.Success();
        }
    }
}
