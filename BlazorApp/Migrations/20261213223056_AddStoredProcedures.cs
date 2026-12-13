using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BlazorApp.Migrations
{
    /// <summary>
    /// Stored procedures used by TransactionService. They live in a migration so they are version-controlled
    /// and reach every database (LocalDB, Azure SQL) the same way the tables do.
    /// </summary>
    public partial class AddStoredProcedures : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Records spending as one atomic unit: lowers the balance, inserts the transaction and adds the
            // amount to every budget goal on the account whose date range covers it.
            //
            // The balance is changed with a single UPDATE (Balance = Balance - @Amount), not read into the app
            // and written back, so two transactions saved at the same moment can't overwrite each other's
            // deduction. The UPDATE also locks the account row until COMMIT, which serializes concurrent adds
            // to the same account.
            //
            // Ownership is part of the WHERE clause: if the account doesn't exist or belongs to another user,
            // nothing is changed and @NewBalance stays NULL.
            migrationBuilder.Sql("""
                CREATE OR ALTER PROCEDURE [dbo].[usp_AddTransaction]
                    @UserAccountId   int,
                    @AccountId       int,
                    @Amount          decimal(18, 2),
                    @TransactionDate datetime2,
                    @Merchant        nvarchar(100),
                    @TransactionId   int            OUTPUT,
                    @NewBalance      decimal(18, 2) OUTPUT,
                    @AccountType     nvarchar(100)  OUTPUT
                AS
                BEGIN
                    SET NOCOUNT ON;
                    SET XACT_ABORT ON; -- any error rolls back the whole transaction

                    SELECT @TransactionId = NULL, @NewBalance = NULL, @AccountType = NULL;

                    BEGIN TRANSACTION;

                    UPDATE [dbo].[BankAccount]
                       SET @NewBalance = [AccountBalance] = [AccountBalance] - @Amount,
                           @AccountType = [AccountType]
                     WHERE [BankAccountId] = @AccountId
                       AND [UserAccountId] = @UserAccountId;

                    IF @@ROWCOUNT = 0
                    BEGIN
                        ROLLBACK TRANSACTION;
                        SET @NewBalance = NULL;
                        RETURN;
                    END;

                    INSERT INTO [dbo].[Transaction] ([AccountId], [TransactionAmount], [TransactionDate], [Merchant])
                    VALUES (@AccountId, @Amount, @TransactionDate, @Merchant);

                    SET @TransactionId = CAST(SCOPE_IDENTITY() AS int);

                    UPDATE [dbo].[BudgetPlan]
                       SET [BudgetExpenditures] = [BudgetExpenditures] + @Amount
                     WHERE [AccountId] = @AccountId
                       AND @TransactionDate BETWEEN [StartDate] AND [EndDate];

                    COMMIT TRANSACTION;
                END;
                """);

            // Total spending per calendar month (1-12) for one of the user's accounts, for the Dashboard chart.
            // The database does the grouping, so the browser gets at most 12 rows instead of the whole history.
            // Months with no spending are left out. An account that isn't the user's returns no rows.
            migrationBuilder.Sql("""
                CREATE OR ALTER PROCEDURE [dbo].[usp_GetSpendingByMonth]
                    @UserAccountId int,
                    @AccountId     int
                AS
                BEGIN
                    SET NOCOUNT ON;

                    SELECT MONTH(t.[TransactionDate])  AS [Month],
                           SUM(t.[TransactionAmount]) AS [Total]
                      FROM [dbo].[Transaction] t
                      INNER JOIN [dbo].[BankAccount] a ON a.[BankAccountId] = t.[AccountId]
                     WHERE t.[AccountId] = @AccountId
                       AND a.[UserAccountId] = @UserAccountId
                     GROUP BY MONTH(t.[TransactionDate])
                     ORDER BY [Month];
                END;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP PROCEDURE IF EXISTS [dbo].[usp_GetSpendingByMonth];");
            migrationBuilder.Sql("DROP PROCEDURE IF EXISTS [dbo].[usp_AddTransaction];");
        }
    }
}
