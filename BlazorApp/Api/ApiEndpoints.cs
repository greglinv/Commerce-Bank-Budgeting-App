using System.Security.Claims;
using BlazorApp.Contracts;
using BlazorApp.Services;
using Microsoft.AspNetCore.Http.HttpResults;

namespace BlazorApp.Api
{
    // REST API, version 1. Every endpoint is a thin HTTP wrapper around the same service interfaces
    // the Blazor pages use, so validation, business rules and per-user ownership checks are shared.
    //
    // Authentication: the site's login cookie. Unauthenticated calls get 401 (see the cookie setup in Program.cs).
    // CSRF: the cookie is SameSite=Lax and request bodies must be JSON, which cross-site HTML forms can't send.
    public static class ApiEndpoints
    {
        public static IEndpointRouteBuilder MapApiV1(this IEndpointRouteBuilder app)
        {
            var api = app.MapGroup("/api/v1")
                .RequireAuthorization()
                // Handlers rely on the signed-in user's ID (the NameIdentifier claim set at login).
                .AddEndpointFilter(async (context, next) =>
                    context.HttpContext.User.GetUserId() is null ? TypedResults.Unauthorized() : await next(context))
                .ProducesProblem(StatusCodes.Status401Unauthorized);

            api.MapUserEndpoints();
            api.MapAccountEndpoints();
            api.MapTransactionEndpoints();
            api.MapBudgetGoalEndpoints();
            api.MapInsightsEndpoints();
            return app;
        }

        // Safe after the group's filter has checked the claim.
        internal static int UserId(this ClaimsPrincipal user) => user.GetUserId()!.Value;
    }

    internal static class ApiProblems
    {
        // Maps a service failure to an RFC 9457 problem details response.
        public static ProblemHttpResult From(ServiceErrorKind kind, string? detail) => kind switch
        {
            ServiceErrorKind.NotFound => NotFound(detail),
            ServiceErrorKind.Conflict => TypedResults.Problem(detail, statusCode: StatusCodes.Status409Conflict, title: "Conflict"),
            _ => TypedResults.Problem(detail, statusCode: StatusCodes.Status400BadRequest, title: "The request is not valid")
        };

        public static ProblemHttpResult From<T>(ServiceResult<T> result) => From(result.ErrorKind, result.Error);
        public static ProblemHttpResult From(ServiceResult result) => From(result.ErrorKind, result.Error);

        // Used for resources that don't exist *and* for ones owned by another user, so the API never reveals which.
        public static ProblemHttpResult NotFound(string? detail = null) =>
            TypedResults.Problem(detail ?? "The resource was not found.", statusCode: StatusCodes.Status404NotFound, title: "Not found");
    }
}
