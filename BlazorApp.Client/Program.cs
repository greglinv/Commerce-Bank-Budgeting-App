using BlazorApp.Client.Services;
using BlazorApp.Contracts;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;

var builder = WebAssemblyHostBuilder.CreateDefault(args);

// Login state comes from the server: it serializes the signed-in user's claims into the page
// (AddAuthenticationStateSerialization in the server's Program.cs), so pages here can read them.
builder.Services.AddAuthorizationCore();
builder.Services.AddCascadingAuthenticationState();
builder.Services.AddAuthenticationStateDeserialization();

// Calls go to the same site that served the page, so the browser sends the login cookie with them.
builder.Services.AddScoped(_ => new HttpClient { BaseAddress = new Uri(builder.HostEnvironment.BaseAddress) });

// Same interfaces as the server's EF Core services, implemented over the REST API instead,
// so the pages are written against IBankAccountService/ITransactionService either way.
builder.Services.AddScoped<IBankAccountService, HttpBankAccountService>();
builder.Services.AddScoped<ITransactionService, HttpTransactionService>();
builder.Services.AddScoped<IBudgetInsightsService, HttpBudgetInsightsService>();

builder.Services.AddBlazorBootstrap();

await builder.Build().RunAsync();
