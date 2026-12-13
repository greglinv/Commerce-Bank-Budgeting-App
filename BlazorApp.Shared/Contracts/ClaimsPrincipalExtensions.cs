using System.Security.Claims;

namespace BlazorApp.Contracts
{
    public static class ClaimsPrincipalExtensions
    {
        // The login cookie stores the user's database ID in the NameIdentifier claim (see Login.razor).
        // In the WebAssembly client the same claims arrive through the serialized authentication state.
        public static int? GetUserId(this ClaimsPrincipal user) =>
            int.TryParse(user.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var id) ? id : null;
    }
}
