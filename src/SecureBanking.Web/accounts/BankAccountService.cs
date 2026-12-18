using System.Globalization;
using Microsoft.EntityFrameworkCore;
using SecureBanking.Web.Data;

namespace SecureBanking.Web.Accounts;

internal sealed class BankAccountService(BankingDbContext database)
{
    private const int RecentActivityLimit = 10;

    public async Task<AccountSummary> CreateAsync(string ownerId, CancellationToken cancellationToken)
    {
        var account = new BankAccount
        {
            Id = Guid.NewGuid(),
            OwnerId = ownerId,
            AccountNumber = $"DEMO-{Guid.NewGuid():N}",
            Currency = "USD"
        };

        database.BankAccounts.Add(account);
        await database.SaveChangesAsync(cancellationToken);
        return Summarize(account);
    }

    public async Task<AccountSummary[]> ListAsync(string ownerId, CancellationToken cancellationToken)
    {
        var accounts = await OwnedAccounts(ownerId).AsNoTracking()
            .OrderBy(account => account.AccountNumber)
            .ToListAsync(cancellationToken);

        return accounts.Select(Summarize).ToArray();
    }

    public async Task<AccountDetails?> FindAsync(string ownerId, Guid accountId, CancellationToken cancellationToken)
    {
        var account = await OwnedAccounts(ownerId).AsNoTracking()
            .Include(account => account.Transactions.OrderByDescending(item => item.Id).Take(RecentActivityLimit))
            .SingleOrDefaultAsync(account => account.Id == accountId, cancellationToken);

        if (account is null)
        {
            return null;
        }

        var activity = account.Transactions.OrderByDescending(item => item.Id)
            .Select(item => new AccountActivity(
                item.Kind.ToString().ToLowerInvariant(), FormatAmount(item.AmountMinorUnits), item.OccurredAt))
            .ToArray();

        return new AccountDetails(
            account.Id, account.AccountNumber, account.Currency, FormatAmount(account.BalanceMinorUnits), activity);
    }

    public async Task<BalanceChangeResult> ChangeBalanceAsync(
        string ownerId, Guid accountId, TransactionKind kind, long amount, CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(amount);
        var account = OwnedAccounts(ownerId).Where(account => account.Id == accountId);
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);

        // Check the current balance in the same SQL statement that changes it.
        var updated = kind switch
        {
            TransactionKind.Deposit => await account
                .Where(account => account.BalanceMinorUnits <= long.MaxValue - amount)
                .ExecuteUpdateAsync(setters => setters.SetProperty(
                    account => account.BalanceMinorUnits, account => account.BalanceMinorUnits + amount), cancellationToken),
            TransactionKind.Withdrawal => await account
                .Where(account => account.BalanceMinorUnits >= amount)
                .ExecuteUpdateAsync(setters => setters.SetProperty(
                    account => account.BalanceMinorUnits, account => account.BalanceMinorUnits - amount), cancellationToken),
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };

        if (updated == 0)
        {
            return await account.AnyAsync(cancellationToken)
                ? BalanceChangeResult.BalanceLimit
                : BalanceChangeResult.AccountNotFound;
        }

        database.BankTransactions.Add(new BankTransaction
        {
            BankAccountId = accountId,
            Kind = kind,
            AmountMinorUnits = amount,
            OccurredAt = DateTimeOffset.UtcNow
        });

        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return BalanceChangeResult.Success;
    }

    private IQueryable<BankAccount> OwnedAccounts(string ownerId) =>
        database.BankAccounts.Where(account => account.OwnerId == ownerId);

    private static AccountSummary Summarize(BankAccount account) =>
        new(account.Id, account.AccountNumber, account.Currency, FormatAmount(account.BalanceMinorUnits));

    private static string FormatAmount(long amount) =>
        (amount / 100m).ToString("F2", CultureInfo.InvariantCulture);
}

internal enum BalanceChangeResult
{
    Success,
    AccountNotFound,
    BalanceLimit
}

internal sealed record AccountSummary(Guid Id, string AccountNumber, string Currency, string Balance);

internal sealed record AccountDetails(
    Guid Id, string AccountNumber, string Currency, string Balance, AccountActivity[] RecentActivity);

internal sealed record AccountActivity(string Kind, string Amount, DateTimeOffset OccurredAt);
