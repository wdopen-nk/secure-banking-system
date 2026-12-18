using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SecureBanking.Web.Data;
using Xunit;

namespace SecureBanking.Tests;

public sealed class BankAccountTests(AuthFixture app) : IClassFixture<AuthFixture>
{
    private const string Password = "Demo-only!123";

    [Fact]
    public async Task BalanceAndActivitySurviveAnApplicationRestart()
    {
        const string email = "accounts-restart@example.test";
        Guid accountId;
        await using (var firstRun = app.WithWebHostBuilder(_ => { }))
        {
            using var browser = AuthFixture.CreateBrowser(firstRun);
            await RegisterAndSignInAsync(browser, email);

            var account = await CreateAccountAsync(browser);
            accountId = account.Id;
            Assert.StartsWith("DEMO-", account.AccountNumber);
            Assert.Equal("USD", account.Currency);
            Assert.Equal("0.00", account.Balance);

            using var deposit = await MoveAsync(browser, accountId, "deposits", "25.30");
            using var withdrawal = await MoveAsync(browser, accountId, "withdrawals", "4.05");
            Assert.Equal(HttpStatusCode.NoContent, deposit.StatusCode);
            Assert.Equal(HttpStatusCode.NoContent, withdrawal.StatusCode);
        }

        await using var secondRun = app.WithWebHostBuilder(_ => { });
        using var returningBrowser = AuthFixture.CreateBrowser(secondRun);
        await SignInAsync(returningBrowser, email);
        var accounts = await returningBrowser.GetFromJsonAsync<AccountSummary[]>("/api/accounts");
        Assert.Equal(accountId, Assert.Single(Assert.IsType<AccountSummary[]>(accounts)).Id);

        var details = await GetAccountAsync(returningBrowser, accountId);
        Assert.Equal("21.25", details.Balance);
        Assert.Collection(details.RecentActivity,
            item => Assert.Equal(("withdrawal", "4.05"), (item.Kind, item.Amount)),
            item => Assert.Equal(("deposit", "25.30"), (item.Kind, item.Amount)));
    }

    [Fact]
    public async Task InvalidAmountsAndOverspendingDoNotChangeTheAccount()
    {
        using var browser = app.CreateBrowser();
        await RegisterAndSignInAsync(browser, "amount-rules@example.test");
        var account = await CreateAccountAsync(browser);

        foreach (var amount in new[] { "", "0", "-1.00", "1.001", "1,23", "1e2", "92233720368547758.08" })
        {
            using var rejected = await MoveAsync(browser, account.Id, "deposits", amount);
            Assert.Equal(HttpStatusCode.BadRequest, rejected.StatusCode);
        }

        using var invalidWithdrawal = await MoveAsync(browser, account.Id, "withdrawals", "0.001");
        using var overdraw = await MoveAsync(browser, account.Id, "withdrawals", "0.01");
        Assert.Equal(HttpStatusCode.BadRequest, invalidWithdrawal.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, overdraw.StatusCode);
        Assert.Contains("insufficient funds", await overdraw.Content.ReadAsStringAsync());

        var unchanged = await GetAccountAsync(browser, account.Id);
        Assert.Equal("0.00", unchanged.Balance);
        Assert.Empty(unchanged.RecentActivity);

        using var largestDeposit = await MoveAsync(browser, account.Id, "deposits", "92233720368547758.07");
        using var overflow = await MoveAsync(browser, account.Id, "deposits", "0.01");
        Assert.Equal(HttpStatusCode.NoContent, largestDeposit.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, overflow.StatusCode);

        var limit = await GetAccountAsync(browser, account.Id);
        Assert.Equal("92233720368547758.07", limit.Balance);
        Assert.Equal(limit.Balance, Assert.Single(limit.RecentActivity).Amount);
    }

    [Fact]
    public async Task GuestsAndOtherUsersCannotAccessAnOwnersAccount()
    {
        using var guest = app.CreateBrowser();
        using var guestList = await guest.GetAsync("/api/accounts");
        using var guestCreate = await ApiTestRequests.PostAsync(guest, "/api/accounts");
        Assert.Equal(HttpStatusCode.Unauthorized, guestList.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, guestCreate.StatusCode);

        using var owner = app.CreateBrowser();
        await RegisterAndSignInAsync(owner, "account-owner@example.test");
        var account = await CreateAccountAsync(owner);

        using var otherUser = app.CreateBrowser();
        await RegisterAndSignInAsync(otherUser, "account-other@example.test");
        var otherAccounts = await otherUser.GetFromJsonAsync<AccountSummary[]>("/api/accounts");
        Assert.Empty(Assert.IsType<AccountSummary[]>(otherAccounts));

        using var otherDetail = await otherUser.GetAsync($"/api/accounts/{account.Id}");
        using var otherDeposit = await MoveAsync(otherUser, account.Id, "deposits", "12.00");
        using var otherWithdrawal = await MoveAsync(otherUser, account.Id, "withdrawals", "0.01");
        Assert.Equal(HttpStatusCode.NotFound, otherDetail.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, otherDeposit.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, otherWithdrawal.StatusCode);
        Assert.Empty((await GetAccountAsync(owner, account.Id)).RecentActivity);
    }

    [Fact]
    public async Task AccountWritesRequireAnAntiforgeryToken()
    {
        using var browser = app.CreateBrowser();
        await RegisterAndSignInAsync(browser, "account-csrf@example.test");

        using var uncheckedCreate = await browser.PostAsync("/api/accounts", null);
        Assert.Equal(HttpStatusCode.BadRequest, uncheckedCreate.StatusCode);

        var account = await CreateAccountAsync(browser);
        using var uncheckedDeposit = await browser.PostAsJsonAsync(
            $"/api/accounts/{account.Id}/deposits", new { amount = "1.00" });
        using var uncheckedWithdrawal = await browser.PostAsJsonAsync(
            $"/api/accounts/{account.Id}/withdrawals", new { amount = "0.50" });
        Assert.Equal(HttpStatusCode.BadRequest, uncheckedDeposit.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, uncheckedWithdrawal.StatusCode);
        Assert.Empty((await GetAccountAsync(browser, account.Id)).RecentActivity);
    }

    [Fact]
    public async Task CompetingWithdrawalsCannotSpendTheSameBalance()
    {
        const string email = "account-concurrency@example.test";
        using var first = app.CreateBrowser();
        using var second = app.CreateBrowser();
        await RegisterAndSignInAsync(first, email);
        await SignInAsync(second, email);
        var account = await CreateAccountAsync(first);
        using var deposit = await MoveAsync(first, account.Id, "deposits", "10.00");
        Assert.Equal(HttpStatusCode.NoContent, deposit.StatusCode);

        var results = await Task.WhenAll(
            MoveAsync(first, account.Id, "withdrawals", "7.00"),
            MoveAsync(second, account.Id, "withdrawals", "7.00"));
        try
        {
            var statuses = results.Select(response => response.StatusCode).OrderBy(status => status);
            Assert.Equal(new[] { HttpStatusCode.NoContent, HttpStatusCode.Conflict }, statuses);
        }
        finally
        {
            foreach (var response in results)
            {
                response.Dispose();
            }
        }

        var details = await GetAccountAsync(first, account.Id);
        Assert.Equal("3.00", details.Balance);
        Assert.Equal("7.00", Assert.Single(details.RecentActivity, item => item.Kind == "withdrawal").Amount);
    }

    [Fact]
    public async Task FailedActivityInsertRollsBackTheBalanceChange()
    {
        using var browser = app.CreateBrowser();
        await RegisterAndSignInAsync(browser, "account-atomicity@example.test");
        var account = await CreateAccountAsync(browser);

        await using var scope = app.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<BankingDbContext>();
        await database.Database.ExecuteSqlRawAsync("""
            CREATE TRIGGER reject_test_activity BEFORE INSERT ON BankTransactions
            BEGIN
                SELECT RAISE(ABORT, 'Simulated activity write failure');
            END;
            """);

        try
        {
            using var deposit = await MoveAsync(browser, account.Id, "deposits", "5.00");
            Assert.Equal(HttpStatusCode.InternalServerError, deposit.StatusCode);

            var details = await GetAccountAsync(browser, account.Id);
            Assert.Equal("0.00", details.Balance);
            Assert.Empty(details.RecentActivity);
        }
        finally
        {
            await database.Database.ExecuteSqlRawAsync("DROP TRIGGER reject_test_activity");
        }
    }

    private static async Task RegisterAndSignInAsync(HttpClient browser, string email)
    {
        using var registered = await ApiTestRequests.PostAsync(browser, "/api/auth/register", new { email, password = Password });
        Assert.Equal(HttpStatusCode.NoContent, registered.StatusCode);
        await SignInAsync(browser, email);
    }

    private static async Task SignInAsync(HttpClient browser, string email)
    {
        using var signedIn = await ApiTestRequests.PostAsync(browser, "/api/auth/sign-in", new { email, password = Password });
        Assert.Equal(HttpStatusCode.NoContent, signedIn.StatusCode);
    }

    private static async Task<AccountSummary> CreateAccountAsync(HttpClient browser)
    {
        using var response = await ApiTestRequests.PostAsync(browser, "/api/accounts");
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return Assert.IsType<AccountSummary>(await response.Content.ReadFromJsonAsync<AccountSummary>());
    }

    private static Task<HttpResponseMessage> MoveAsync(HttpClient browser, Guid id, string operation, string amount) =>
        ApiTestRequests.PostAsync(browser, $"/api/accounts/{id}/{operation}", new { amount });

    private static async Task<AccountDetail> GetAccountAsync(HttpClient browser, Guid id) =>
        Assert.IsType<AccountDetail>(await browser.GetFromJsonAsync<AccountDetail>($"/api/accounts/{id}"));

    private sealed record AccountSummary(Guid Id, string AccountNumber, string Currency, string Balance);
    private sealed record AccountDetail(string Balance, Activity[] RecentActivity);
    private sealed record Activity(string Kind, string Amount);
}
