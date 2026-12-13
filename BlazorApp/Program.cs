using BlazorApp.Api;
using BlazorApp.Components;
using Scalar.AspNetCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using BlazorApp.Data;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.AspNetCore.Components;


var builder = WebApplication.CreateBuilder(args);
// On Azure App Service, send logs to the App Service log stream / log files
// (enable via App Service logs > Application logging). No effect when running locally.
builder.Logging.AddAzureWebAppDiagnostics();

builder.Services.AddDbContextFactory<BlazorAppContext>(options =>
    options.UseSqlServer(
        builder.Configuration.GetConnectionString("BlazorAppContext") ?? throw new InvalidOperationException("Connection string 'BlazorAppContext' not found."),
        // Azure SQL (especially the free/serverless tier) auto-pauses when idle and the first
        // connection after a pause can fail while it resumes. Retry transient failures instead of erroring.
        sql => sql.EnableRetryOnFailure(maxRetryCount: 6, maxRetryDelay: TimeSpan.FromSeconds(10), errorNumbersToAdd: null)));

builder.Services.AddQuickGridEntityFrameworkAdapter();

builder.Services.AddDatabaseDeveloperPageExceptionFilter();


builder.Services.AddSingleton<BlazorApp.Services.OllamaService>();

// Service layer: pages depend on these interfaces (BlazorApp.Contracts) instead of the database context,
// so business rules and per-user data access live in one place and can be reused by a future API.
builder.Services.AddScoped<IPasswordHasher<BlazorApp.Models.UserAccount>, PasswordHasher<BlazorApp.Models.UserAccount>>();
builder.Services.AddScoped<BlazorApp.Contracts.IUserAccountService, BlazorApp.Services.UserAccountService>();
builder.Services.AddScoped<BlazorApp.Contracts.IBankAccountService, BlazorApp.Services.BankAccountService>();
builder.Services.AddScoped<BlazorApp.Contracts.ITransactionService, BlazorApp.Services.TransactionService>();
builder.Services.AddScoped<BlazorApp.Contracts.IBudgetGoalService, BlazorApp.Services.BudgetGoalService>();




// Authentication?
// I was following this video here: https://www.youtube.com/watch?v=GKvEuA80FAE
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.Cookie.Name = "auth_token"; // Custom cookie name
        options.LoginPath = "/login";
        options.Cookie.MaxAge = TimeSpan.FromDays(7);
        options.AccessDeniedPath = "/access-denied";

        // Pages redirect to /login, but API callers need a status code they can act on, not an HTML page.
        options.Events.OnRedirectToLogin = context => RedirectOrStatus(context, StatusCodes.Status401Unauthorized);
        options.Events.OnRedirectToAccessDenied = context => RedirectOrStatus(context, StatusCodes.Status403Forbidden);

        static Task RedirectOrStatus(Microsoft.AspNetCore.Authentication.RedirectContext<CookieAuthenticationOptions> context, int apiStatusCode)
        {
            if (context.Request.Path.StartsWithSegments("/api"))
                context.Response.StatusCode = apiStatusCode;
            else
                context.Response.Redirect(context.RedirectUri);
            return Task.CompletedTask;
        }
    });
// Authorization
builder.Services.AddAuthorization();
// Passing the authentication state thoughout the application
builder.Services.AddCascadingAuthenticationState();


//Blazor Bootstrap service
builder.Services.AddBlazorBootstrap();


// Add services to the container.
// Server-rendered pages run on the server (InteractiveServer); pages in BlazorApp.Client run in the browser
// (InteractiveWebAssembly) and use the REST API. The signed-in user's claims, including the user ID, are
// serialized into the page so WebAssembly components know who is logged in.
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents()
    .AddInteractiveWebAssemblyComponents()
    .AddAuthenticationStateSerialization(options => options.SerializeAllClaims = true);

// REST API support: RFC 9457 problem details for errors, and an OpenAPI document describing /api/v1.
builder.Services.AddProblemDetails();
builder.Services.AddOpenApi(options => options.AddDocumentTransformer((document, context, cancellationToken) =>
{
    document.Info.Title = "Commerce Bank Budgeting API";
    document.Info.Description =
        "REST API for bank accounts, transactions and budget goals. " +
        "Sign in on the website first: the API uses the same login cookie, and every endpoint only sees the signed-in user's data.";
    return Task.CompletedTask;
}));

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    // API requests get a JSON problem details response for unexpected errors instead of the HTML error page.
    app.UseWhen(context => context.Request.Path.StartsWithSegments("/api"), api => api.UseExceptionHandler());
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}
else
{
    // Development-only: lets the EF error page apply pending migrations. Must not be exposed in production.
    app.UseMigrationsEndPoint();
    app.UseWebAssemblyDebugging();
}

// The scaffolded CRUD pages (/useraccounts, /transactions, /bankaccounts, /budgetplans) are debug tools
// that show and edit every user's data, including password hashes. Only serve them in Development,
// unless explicitly re-enabled with the "EnableDebugPages" setting.
if (!app.Environment.IsDevelopment() && !app.Configuration.GetValue<bool>("EnableDebugPages"))
{
    string[] debugPrefixes = ["/useraccounts", "/transactions", "/bankaccounts", "/budgetplans"];
    app.Use(async (context, next) =>
    {
        if (debugPrefixes.Any(p => context.Request.Path.StartsWithSegments(p, StringComparison.OrdinalIgnoreCase)))
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }
        await next();
    });
}

app.UseHttpsRedirection();

// Serves wwwroot plus the WebAssembly client's files (_framework/...) from the build's static asset manifest,
// with compression and cache headers. Required for blazor.web.js once the app has a WebAssembly project.
app.MapStaticAssets();

// Also for authentication and authorization
// https://www.youtube.com/watch?v=GKvEuA80FAE
app.UseAuthentication();
app.UseAuthorization();
// For some reason this has to be after authentication. If antiforgery issues are giving you trouble, this is the place to temporarily (or permanently) comment out
app.UseAntiforgery();

// REST API (see Api/ApiEndpoints.cs) and its documentation:
// /openapi/v1.json is the machine-readable spec, /scalar is an interactive page for trying the endpoints.
app.MapApiV1();
app.MapOpenApi();
app.MapScalarApiReference();

app.MapRazorComponents<App>()
    .WithStaticAssets()
    .AddInteractiveServerRenderMode()
    .AddInteractiveWebAssemblyRenderMode();

app.Run();
