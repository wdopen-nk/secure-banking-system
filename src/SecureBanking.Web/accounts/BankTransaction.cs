namespace SecureBanking.Web.Accounts;

public sealed class BankTransaction
{
    public long Id { get; init; }
    public Guid BankAccountId { get; init; }
    public TransactionKind Kind { get; init; }
    public long AmountMinorUnits { get; init; }
    public DateTimeOffset OccurredAt { get; init; }
}

public enum TransactionKind
{
    Deposit = 1,
    Withdrawal = 2
}
