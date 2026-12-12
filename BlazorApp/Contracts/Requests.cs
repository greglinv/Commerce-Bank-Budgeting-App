using System.ComponentModel.DataAnnotations;

namespace BlazorApp.Contracts
{
    // Input models. Mutable classes so Blazor forms can bind to them; the data annotations are
    // checked by the forms and again by the services, so the rules hold for any caller.

    public class SignupRequest
    {
        [Required(ErrorMessage = "Enter your email.")]
        [EmailAddress(ErrorMessage = "Enter a valid email address.")]
        [StringLength(256)]
        public string? Email { get; set; }

        [Required(ErrorMessage = "Enter a password.")]
        [StringLength(100, MinimumLength = 8, ErrorMessage = "Passwords must be at least 8 characters.")]
        public string? Password { get; set; }

        [Required(ErrorMessage = "Enter your first name.")]
        [StringLength(100)]
        public string? FirstName { get; set; }

        [Required(ErrorMessage = "Enter your last name.")]
        [StringLength(100)]
        public string? LastName { get; set; }
    }

    public class UpdateProfileRequest
    {
        [Required(ErrorMessage = "Enter your email.")]
        [EmailAddress(ErrorMessage = "Enter a valid email address.")]
        [StringLength(256)]
        public string? Email { get; set; }

        [Required(ErrorMessage = "Enter your first name.")]
        [StringLength(100)]
        public string? FirstName { get; set; }

        [Required(ErrorMessage = "Enter your last name.")]
        [StringLength(100)]
        public string? LastName { get; set; }
    }

    public class CreateBankAccountRequest
    {
        public static readonly string[] AccountTypes = ["Checking", "Savings", "Loan"];

        [Required(ErrorMessage = "Choose an account type.")]
        public string AccountType { get; set; } = "Checking";

        [Range(-1_000_000_000, 1_000_000_000, ErrorMessage = "Enter a realistic starting balance.")]
        public decimal InitialBalance { get; set; }
    }

    public class CreateTransactionRequest
    {
        public DateTime TransactionDate { get; set; } = DateTime.Today;

        [Required(ErrorMessage = "Enter a merchant.")]
        [StringLength(100, ErrorMessage = "Merchant must be 100 characters or fewer.")]
        public string? Merchant { get; set; }

        // Spending amount (money out). Positive values only.
        [Required(ErrorMessage = "Enter an amount greater than 0.")]
        [Range(0.01, 1_000_000_000, ErrorMessage = "Enter an amount greater than 0.")]
        public decimal? Amount { get; set; }
    }

    public class CreateBudgetGoalRequest
    {
        [Required(ErrorMessage = "Enter a budget name.")]
        [StringLength(100, ErrorMessage = "Budget name must be 100 characters or fewer.")]
        public string? BudgetName { get; set; }

        [Range(0.01, 1_000_000_000, ErrorMessage = "Enter a budget amount greater than 0.")]
        public decimal BudgetAmount { get; set; }

        public DateTime StartDate { get; set; } = new(DateTime.Today.Year, DateTime.Today.Month, 1);

        public DateTime EndDate { get; set; } = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1).AddMonths(1).AddDays(-1);
    }
}
