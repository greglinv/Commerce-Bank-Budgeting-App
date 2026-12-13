using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BlazorApp.Migrations
{
    /// <summary>
    /// Adds the foreign keys, indexes and check constraints that the Initial migration left out.
    ///
    /// Existing databases can already hold rows that break the new rules (transactions whose account was
    /// deleted, and old test rows that stored spending as negative amounts). This migration deletes
    /// nothing. Each constraint is added WITH NOCHECK, so it applies to every new or changed row at once,
    /// and is then validated against the existing rows only if they all pass. SQL Server marks a
    /// validated constraint as "trusted" and can use it to optimize queries. To trust the rest later,
    /// clean up the offending rows and run: ALTER TABLE [table] WITH CHECK CHECK CONSTRAINT [name].
    /// </summary>
    public partial class AddRelationalConstraints : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "BudgetName",
                table: "BudgetPlan",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");

            migrationBuilder.CreateIndex(
                name: "IX_Transaction_AccountId_TransactionDate",
                table: "Transaction",
                columns: new[] { "AccountId", "TransactionDate" });

            migrationBuilder.CreateIndex(
                name: "IX_BudgetPlan_AccountId",
                table: "BudgetPlan",
                column: "AccountId");

            migrationBuilder.CreateIndex(
                name: "IX_BankAccount_UserAccountId",
                table: "BankAccount",
                column: "UserAccountId");

            AddConstraint(migrationBuilder, "BankAccount", "FK_BankAccount_UserAccount_UserAccountId",
                "FOREIGN KEY ([UserAccountId]) REFERENCES [UserAccount] ([UserAccountId]) ON DELETE CASCADE",
                violations: "SELECT 1 FROM [BankAccount] a WHERE NOT EXISTS (SELECT 1 FROM [UserAccount] u WHERE u.[UserAccountId] = a.[UserAccountId])");

            AddConstraint(migrationBuilder, "Transaction", "FK_Transaction_BankAccount_AccountId",
                "FOREIGN KEY ([AccountId]) REFERENCES [BankAccount] ([BankAccountId]) ON DELETE CASCADE",
                violations: "SELECT 1 FROM [Transaction] t WHERE NOT EXISTS (SELECT 1 FROM [BankAccount] a WHERE a.[BankAccountId] = t.[AccountId])");

            AddConstraint(migrationBuilder, "BudgetPlan", "FK_BudgetPlan_BankAccount_AccountId",
                "FOREIGN KEY ([AccountId]) REFERENCES [BankAccount] ([BankAccountId]) ON DELETE CASCADE",
                violations: "SELECT 1 FROM [BudgetPlan] g WHERE NOT EXISTS (SELECT 1 FROM [BankAccount] a WHERE a.[BankAccountId] = g.[AccountId])");

            AddConstraint(migrationBuilder, "Transaction", "CK_Transaction_Amount_Positive",
                "CHECK ([TransactionAmount] > 0)",
                violations: "SELECT 1 FROM [Transaction] WHERE NOT ([TransactionAmount] > 0)");

            AddConstraint(migrationBuilder, "BudgetPlan", "CK_BudgetPlan_Amount_Positive",
                "CHECK ([BudgetAmount] > 0)",
                violations: "SELECT 1 FROM [BudgetPlan] WHERE NOT ([BudgetAmount] > 0)");

            AddConstraint(migrationBuilder, "BudgetPlan", "CK_BudgetPlan_Dates",
                "CHECK ([EndDate] >= [StartDate])",
                violations: "SELECT 1 FROM [BudgetPlan] WHERE NOT ([EndDate] >= [StartDate])");
        }

        // Adds the constraint without checking existing rows, then validates it if no existing row breaks it.
        private static void AddConstraint(MigrationBuilder migrationBuilder, string table, string name, string definition, string violations)
        {
            migrationBuilder.Sql($"ALTER TABLE [{table}] WITH NOCHECK ADD CONSTRAINT [{name}] {definition};");
            migrationBuilder.Sql($"IF NOT EXISTS ({violations}) ALTER TABLE [{table}] WITH CHECK CHECK CONSTRAINT [{name}];");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_BankAccount_UserAccount_UserAccountId",
                table: "BankAccount");

            migrationBuilder.DropForeignKey(
                name: "FK_BudgetPlan_BankAccount_AccountId",
                table: "BudgetPlan");

            migrationBuilder.DropForeignKey(
                name: "FK_Transaction_BankAccount_AccountId",
                table: "Transaction");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Transaction_Amount_Positive",
                table: "Transaction");

            migrationBuilder.DropCheckConstraint(
                name: "CK_BudgetPlan_Amount_Positive",
                table: "BudgetPlan");

            migrationBuilder.DropCheckConstraint(
                name: "CK_BudgetPlan_Dates",
                table: "BudgetPlan");

            migrationBuilder.DropIndex(
                name: "IX_Transaction_AccountId_TransactionDate",
                table: "Transaction");

            migrationBuilder.DropIndex(
                name: "IX_BudgetPlan_AccountId",
                table: "BudgetPlan");

            migrationBuilder.DropIndex(
                name: "IX_BankAccount_UserAccountId",
                table: "BankAccount");

            migrationBuilder.AlterColumn<string>(
                name: "BudgetName",
                table: "BudgetPlan",
                type: "nvarchar(max)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(100)",
                oldMaxLength: 100);
        }
    }
}
