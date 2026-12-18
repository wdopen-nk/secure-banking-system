using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using SecureBanking.Web.Accounts;

namespace SecureBanking.Web.Data;

public sealed class BankingDbContext(DbContextOptions<BankingDbContext> options)
    : IdentityDbContext(options)
{
    public DbSet<BankAccount> BankAccounts => Set<BankAccount>();
    public DbSet<BankTransaction> BankTransactions => Set<BankTransaction>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<BankAccount>(account =>
        {
            account.Property(item => item.AccountNumber).HasMaxLength(37);
            account.Property(item => item.Currency).HasMaxLength(3);
            account.HasIndex(item => item.AccountNumber).IsUnique();
            account.HasOne<IdentityUser>().WithMany().HasForeignKey(item => item.OwnerId)
                .OnDelete(DeleteBehavior.Restrict);
            account.ToTable(table => table.HasCheckConstraint(
                "CK_BankAccounts_NonNegativeBalance", "BalanceMinorUnits >= 0"));
        });

        builder.Entity<BankTransaction>(transaction =>
        {
            transaction.HasOne<BankAccount>().WithMany(account => account.Transactions)
                .HasForeignKey(item => item.BankAccountId).OnDelete(DeleteBehavior.Restrict);
            transaction.ToTable(table =>
            {
                table.HasCheckConstraint("CK_BankTransactions_PositiveAmount", "AmountMinorUnits > 0");
                table.HasCheckConstraint("CK_BankTransactions_Kind", "Kind IN (1, 2)");
            });
        });
    }
}
