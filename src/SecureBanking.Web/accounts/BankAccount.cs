namespace SecureBanking.Web.Accounts;

public sealed class BankAccount
{
    public Guid Id { get; init; }
    public required string OwnerId { get; init; }
    public required string AccountNumber { get; init; }
    public required string Currency { get; init; }
    public long BalanceMinorUnits { get; set; }
    public List<BankTransaction> Transactions { get; } = [];
}
