using System.Security.Claims;
using BlazorApp.Contracts;
using Microsoft.AspNetCore.Http.HttpResults;

namespace BlazorApp.Api
{
    internal static class UserEndpoints
    {
        public static void MapUserEndpoints(this RouteGroupBuilder api)
        {
            var users = api.MapGroup("/users").WithTags("Users");

            users.MapGet("/me", GetMe)
                .WithName("GetCurrentUser")
                .WithSummary("Get the signed-in user's profile")
                .ProducesProblem(StatusCodes.Status404NotFound);

            users.MapPut("/me", UpdateMe)
                .WithName("UpdateCurrentUser")
                .WithSummary("Update the signed-in user's email and name")
                .ProducesProblem(StatusCodes.Status400BadRequest)
                .ProducesProblem(StatusCodes.Status404NotFound)
                .ProducesProblem(StatusCodes.Status409Conflict);
        }

        private static async Task<Results<Ok<UserProfileDto>, ProblemHttpResult>> GetMe(ClaimsPrincipal user, IUserAccountService users)
        {
            var profile = await users.GetProfileAsync(user.UserId());
            return profile is null ? ApiProblems.NotFound("Your account could not be found.") : TypedResults.Ok(profile);
        }

        private static async Task<Results<NoContent, ProblemHttpResult>> UpdateMe(
            UpdateProfileRequest request, ClaimsPrincipal user, IUserAccountService users)
        {
            var result = await users.UpdateProfileAsync(user.UserId(), request);
            return result.Succeeded ? TypedResults.NoContent() : ApiProblems.From(result);
        }
    }
}
