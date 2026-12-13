# Commerce Bank Budgeting App

A responsive, full-stack financial management web application built with Microsoft Blazor and Entity Framework Core. This system was developed as a high-fidelity prototype for Commerce Bank to demonstrate modern budgeting solutions and AI-integrated financial advisory.

## Core Features

* **Secure Authentication:** User lifecycle management including signup, login, and prototype password recovery via Twilio SendGrid.
* **Dynamic Budgeting:** Robust tracking systems allowing users to create, manage, and monitor budgets across custom date ranges.
* **Transaction Engine:** Real-time logging and account-linked financial transaction history.
* **AI Financial Advisor:** Advanced integration with the Ollama AI chatbot to provide personalized, data-driven financial tips.

## Technology Stack

* **Frontend:** Microsoft Blazor: Interactive Server pages, plus a Blazor WebAssembly dashboard that runs in the browser and calls the REST API
* **Backend:** ASP.NET Core
* **ORM/Database:** Entity Framework Core with SQL Server (LocalDB locally, Azure SQL in production), plus T-SQL stored procedures
* **External Services:** * Twilio SendGrid (Email Communication)
    * Ollama (Local LLM for AI Advisory)

## System Architecture

The solution has three projects:

| Project | Runs on | Contains |
|---|---|---|
| `BlazorApp` | Server (ASP.NET Core) | Server-rendered pages, the REST API, EF Core services and the database |
| `BlazorApp.Client` | Browser (Blazor WebAssembly) | The dashboard and HTTP implementations of the service interfaces |
| `BlazorApp.Shared` | Both | Service interfaces, DTOs and validated request models (`Contracts/`) |

```
 Browser                                     Server
 ---------------------------------           ------------------------------------------
 Dashboard (WebAssembly)                     Pages (Interactive Server)
   |                                           |
 IBankAccountService / ITransactionService   Service interfaces (BlazorApp.Shared)
   = HttpBankAccountService,                   = EF Core services (BlazorApp/Services)
     HttpTransactionService                    |
   |                                         Entity Framework Core -> SQL Server / Azure SQL
   +---- HTTPS, JSON ----> REST API (/api/v1) --^
```

* **Shared contracts:** both sides program against the same interfaces in `BlazorApp.Shared`. On the server they are implemented with EF Core; in the browser, with `HttpClient` calls to the REST API. The dashboard code doesn't know which one it gets.
* **Services** (`BlazorApp/Services`): business rules (balance updates, budget goal totals, validation) and data access. Every query is scoped to the signed-in user's ID, so server pages, the API and the WebAssembly client all get the same rules and ownership checks.
* **Login state in the browser:** the server serializes the signed-in user's claims into the page (`AddAuthenticationStateSerialization`), and the client reads them (`AddAuthenticationStateDeserialization`). API calls are same-origin, so the browser sends the login cookie automatically.
* **Data model:** four tables, `UserAccount` 1-* `BankAccount` 1-* `Transaction`, and `BankAccount` 1-* `BudgetPlan`. Foreign keys with cascade delete, an index on `Transaction (AccountId, TransactionDate)`, and check constraints (spending amounts and budget amounts are positive, a goal's end date is not before its start). `AccountBalance` and `BudgetExpenditures` are stored running totals (deliberately denormalized for fast reads), kept up to date on every write.
* **Stored procedures** (created in the `AddStoredProcedures` migration and called from `TransactionService`):
  * `usp_AddTransaction` checks that the account is the user's, lowers the balance, inserts the transaction and updates matching budget goals in one database transaction. The balance changes with a single `UPDATE ... SET AccountBalance = AccountBalance - @Amount`, so transactions saved at the same moment can't overwrite each other.
  * `usp_GetSpendingByMonth` totals an account's spending per calendar month for the dashboard chart, so the browser gets at most 12 rows instead of the whole history.
* **First visit:** the dashboard downloads the .NET WebAssembly runtime (about 3 MB compressed) once; the browser caches it after that.

## REST API

Version 1 of the API lives under `/api/v1` and uses the same login cookie as the website: sign in on the site, then call the API from the same browser. Every endpoint only returns or changes the signed-in user's data.

| Method | Route | Description |
|---|---|---|
| GET / PUT | `/api/v1/users/me` | Read or update the signed-in user's profile |
| GET / POST | `/api/v1/accounts` | List or open bank accounts |
| GET | `/api/v1/accounts/{accountId}` | One bank account |
| GET / POST | `/api/v1/accounts/{accountId}/transactions` | Paged transactions (`?page=1&pageSize=20`) or record spending |
| GET | `/api/v1/accounts/{accountId}/transactions/{transactionId}` | One transaction |
| GET | `/api/v1/accounts/{accountId}/spending/by-month` | Spending totals per calendar month (1-12), for charts |
| POST | `/api/v1/accounts/{accountId}/transactions/sample` | Load six months of demo data into an empty account |
| GET / POST | `/api/v1/accounts/{accountId}/budgets` | List or create budget goals |
| GET / DELETE | `/api/v1/budgets/{goalId}` | One budget goal |

* **Responses:** JSON. Creates return `201 Created` with a `Location` header; deletes and updates return `204 No Content`.
* **Errors:** [RFC 9457 problem details](https://www.rfc-editor.org/rfc/rfc9457): `400` invalid input, `401` not signed in, `404` not found (also used for other users' data, so it isn't revealed), `409` conflict (e.g. email already in use), `415` non-JSON body.
* **Documentation:** the OpenAPI spec is served at `/openapi/v1.json`, and an interactive reference for trying the endpoints is at `/scalar`.

Example (in the browser console while signed in):

```js
await fetch('/api/v1/accounts/1/transactions', {
  method: 'POST',
  headers: { 'Content-Type': 'application/json' },
  body: JSON.stringify({ merchant: 'Coffee Shop', amount: 4.5 })
}).then(r => r.json());
```

## Setup Instructions

Requires the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) and SQL Server LocalDB (installed with Visual Studio).

1. **Clone the Repository**:
   ```bash
   git clone [https://github.com/greglinv/Commerce-Bank-Budgeting-App.git](https://github.com/greglinv/Commerce-Bank-Budgeting-App.git)
   cd Commerce-Bank-Budgeting-App
   ```
2. **Database Migration:** ensure LocalDB is installed, then from the `BlazorApp` folder run `dotnet tool restore` and `dotnet ef database update`. This creates the tables, constraints and stored procedures.
3. **Run Application:** from the `BlazorApp` folder, run `dotnet run`. This builds `BlazorApp.Client` and `BlazorApp.Shared` too. Open the `BlazorApp/BlazorApp.sln` solution in Visual Studio to work on all three projects; publishing `BlazorApp` includes the WebAssembly client.

## Configuration

Secrets are never stored in source control. Locally, use .NET user secrets (from the `BlazorApp` folder); in Azure, use App Service environment variables (`:` becomes `__`, e.g. `Twilio__AuthToken`).

| Setting | Purpose | Default |
|---|---|---|
| `ConnectionStrings:BlazorAppContext` | SQL Server / Azure SQL connection | LocalDB (`appsettings.json`) |
| `Twilio:AccountSid`, `Twilio:AuthToken`, `Twilio:VerifyServiceSid` | Password-recovery email via Twilio Verify | none (recovery shows "not configured") |
| `Ollama:Url`, `Ollama:Model` | Ollama server for AI features | `http://localhost:11434`, `llama3.2` |
| `EnableDebugPages` | Serve the scaffolded CRUD pages (`/useraccounts`, `/transactions`, ...) outside Development | `false` |

```powershell
dotnet user-secrets set "Twilio:AccountSid" "<your account SID>"
dotnet user-secrets set "Twilio:AuthToken" "<your auth token>"
dotnet user-secrets set "Twilio:VerifyServiceSid" "<your Verify service SID>"
```

## Deploying to Azure (free tiers)

Uses an App Service **Free F1** plan and the **Azure SQL Database free offer**.

1. **Database:** In the Azure portal, create an Azure SQL Database and click **Apply offer** for the free offer. Set *behavior when free limit is reached* to **Auto-pause the database until next month** (prevents charges). Use SQL authentication. Under Networking, allow Azure services and add your client IP.
2. **Schema:** From the `BlazorApp` folder, apply the migrations to Azure SQL:
   ```powershell
   dotnet tool restore
   dotnet ef database update --connection "Server=tcp:<server>.database.windows.net,1433;Database=<db>;User ID=<user>;Password=<password>;Encrypt=True;"
   ```
   Apply new migrations **before** publishing code that depends on them: adding a transaction calls the `usp_AddTransaction` stored procedure, which only exists once the migrations have run.

   **Existing data and constraints:** the `AddRelationalConstraints` migration never deletes rows. If old rows break a new rule (for example, transactions whose account was deleted), that constraint is still enforced for new and changed rows but is left *untrusted*. To see which constraints are untrusted, run `SELECT name FROM sys.foreign_keys WHERE is_not_trusted = 1 UNION ALL SELECT name FROM sys.check_constraints WHERE is_not_trusted = 1`. After cleaning up the offending rows, run `ALTER TABLE [<table>] WITH CHECK CHECK CONSTRAINT [<name>]` to validate it.
3. **Web app:** Create an App Service (Publish: Code, Runtime stack: **.NET 10 (LTS)**, OS: Windows, Pricing plan: **Free F1**). Under *Configuration*, turn **Web sockets On** (required by Blazor Server). Under *Environment variables*, add a connection string named `BlazorAppContext` (type **SQLAzure**) and the `Twilio__*` settings.
4. **Publish:** In Visual Studio, right-click the project → **Publish** → Azure → App Service, and pick the web app. (If you use GitHub Actions instead, the project lives in `BlazorApp/`, not the repo root.)

**Azure for Students:** subscriptions can only deploy to a few regions. If creation fails with `RequestDisallowedByAzure`, pick another region (Policy → Assignments → *Allowed resource deployment regions* lists them) and put the database and web app in the same one.

**Free-tier notes:** F1 has no Always On, so the first request after idle is slow; the free database also pauses and resumes (the app retries the connection automatically). F1 allows about 5 concurrent WebSocket connections, i.e. ~5 simultaneous users. There is no Ollama server in Azure, so AI features need `Ollama:Url` pointed at a reachable server.
