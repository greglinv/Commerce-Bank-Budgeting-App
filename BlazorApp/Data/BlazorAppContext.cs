using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using BlazorApp.Models;

namespace BlazorApp.Data
{
    public class BlazorAppContext : DbContext
    {
        public BlazorAppContext (DbContextOptions<BlazorAppContext> options)
            : base(options)
        {
        }
        // Don't touch this
        public DbSet<BlazorApp.Models.UserAccount> UserAccount { get; set; } = default!;
        public DbSet<BlazorApp.Models.BankAccount> BankAccount { get; set; } = default!;
        public DbSet<BlazorApp.Models.BudgetPlan> BudgetPlan { get; set; } = default!;
        public DbSet<BlazorApp.Models.Transaction> Transaction { get; set; } = default!;

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<UserAccount>()
                .HasIndex(u => u.Email)
                .IsUnique();

            // Relationships: UserAccount 1-* BankAccount 1-* Transaction, and BankAccount 1-* BudgetPlan.
            // Foreign keys make the database reject rows that point at a missing user or account, and
            // deleting a user or account removes its dependent rows instead of leaving orphans.
            // (The constraints are created in the AddRelationalConstraints migration.)
            modelBuilder.Entity<BankAccount>()
                .HasOne<UserAccount>().WithMany()
                .HasForeignKey(a => a.UserAccountId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<Transaction>()
                .HasOne<BankAccount>().WithMany()
                .HasForeignKey(t => t.AccountId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<BudgetPlan>()
                .HasOne<BankAccount>().WithMany()
                .HasForeignKey(g => g.AccountId)
                .OnDelete(DeleteBehavior.Cascade);

            // The most common query: one account's transactions, newest first (Dashboard list, chart, goals).
            // Also serves as the index for the foreign key.
            modelBuilder.Entity<Transaction>()
                .HasIndex(t => new { t.AccountId, t.TransactionDate });

            // Business rules the database enforces too, so no caller can bypass them.
            // Spending amounts are positive (money out); the API and forms validate the same rule.
            modelBuilder.Entity<Transaction>()
                .ToTable(t => t.HasCheckConstraint("CK_Transaction_Amount_Positive", "[TransactionAmount] > 0"));

            modelBuilder.Entity<BudgetPlan>(goal =>
            {
                goal.Property(g => g.BudgetName).HasMaxLength(100);
                goal.ToTable(t =>
                {
                    t.HasCheckConstraint("CK_BudgetPlan_Amount_Positive", "[BudgetAmount] > 0");
                    t.HasCheckConstraint("CK_BudgetPlan_Dates", "[EndDate] >= [StartDate]");
                });
            });

            base.OnModelCreating(modelBuilder);
        }

        // Business rules (balance updates, budget goal totals) live in the services under /Services,
        // not in SaveChanges, so the database context only handles persistence.
    }
}
