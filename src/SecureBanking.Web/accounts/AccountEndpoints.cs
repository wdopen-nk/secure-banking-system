using System.Globalization;
using System.Security.Claims;
using System.Text.RegularExpressions;
using SecureBanking.Web.Auth;

namespace SecureBanking.Web.Accounts;

internal static class AccountEndpoints
{
    private static readonly Regex AmountPattern = new(@"\A[0-9]{1,17}(\.[0-9]{1,2})?\z");

    public static void Map(WebApplication app)
    {
        var accounts = app.MapGroup("/api/accounts").RequireAuthorization(policy =>
            policy.RequireAuthenticatedUser().RequireClaim(ClaimTypes.NameIdentifier));

        accounts.MapGet("", ListAsync);
        accounts.MapGet("/{id:guid}", GetAsync);

        var forms = accounts.MapGroup("").AddEndpointFilter(AntiforgeryFilter.ValidateAsync);
        forms.MapPost("", CreateAsync);
        forms.MapPost("/{id:guid}/deposits", DepositAsync);
        forms.MapPost("/{id:guid}/withdrawals", WithdrawAsync);
    }

    private static async Task<IResult> ListAsync(
        HttpContext context, BankAccountService accounts, CancellationToken cancellationToken)
    {
        context.Response.Headers.CacheControl = "no-store";
        return Results.Ok(await accounts.ListAsync(OwnerId(context.User), cancellationToken));
    }

    private static async Task<IResult> GetAsync(
        Guid id, HttpContext context, BankAccountService accounts, CancellationToken cancellationToken)
    {
        context.Response.Headers.CacheControl = "no-store";
        var account = await accounts.FindAsync(OwnerId(context.User), id, cancellationToken);
        return account is null ? Results.NotFound() : Results.Ok(account);
    }

    private static async Task<IResult> CreateAsync(
        ClaimsPrincipal user, BankAccountService accounts, CancellationToken cancellationToken)
    {
        var account = await accounts.CreateAsync(OwnerId(user), cancellationToken);
        return Results.Created($"/api/accounts/{account.Id}", account);
    }

    private static Task<IResult> DepositAsync(
        Guid id, AmountRequest request, ClaimsPrincipal user, BankAccountService accounts, CancellationToken cancellationToken) =>
        ChangeBalanceAsync(id, request, user, accounts, TransactionKind.Deposit, cancellationToken);

    private static Task<IResult> WithdrawAsync(
        Guid id, AmountRequest request, ClaimsPrincipal user, BankAccountService accounts, CancellationToken cancellationToken) =>
        ChangeBalanceAsync(id, request, user, accounts, TransactionKind.Withdrawal, cancellationToken);

    private static async Task<IResult> ChangeBalanceAsync(
        Guid id, AmountRequest request, ClaimsPrincipal user, BankAccountService accounts,
        TransactionKind kind, CancellationToken cancellationToken)
    {
        if (!TryParseAmount(request.Amount, out var amount))
        {
            return Results.Problem(
                title: "Enter a positive amount with up to two decimal places, using a dot as the separator.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        var result = await accounts.ChangeBalanceAsync(OwnerId(user), id, kind, amount, cancellationToken);
        return result switch
        {
            BalanceChangeResult.Success => Results.NoContent(),
            BalanceChangeResult.AccountNotFound => Results.NotFound(),
            BalanceChangeResult.BalanceLimit => Results.Problem(
                title: kind == TransactionKind.Withdrawal
                    ? "The account has insufficient funds."
                    : "This deposit would exceed the account balance limit.",
                statusCode: StatusCodes.Status409Conflict),
            _ => throw new InvalidOperationException("Unexpected balance change result.")
        };
    }

    private static bool TryParseAmount(string? text, out long amount)
    {
        amount = 0;

        var input = text?.Trim();
        if (input is null || input.Length > 20 || !AmountPattern.IsMatch(input))
        {
            return false;
        }

        var minorUnits = decimal.Parse(input, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture) * 100m;
        if (minorUnits <= 0 || minorUnits > long.MaxValue)
        {
            return false;
        }

        amount = (long)minorUnits;
        return true;
    }

    private static string OwnerId(ClaimsPrincipal user) => user.FindFirstValue(ClaimTypes.NameIdentifier)!;

    private sealed record AmountRequest(string? Amount);
}
