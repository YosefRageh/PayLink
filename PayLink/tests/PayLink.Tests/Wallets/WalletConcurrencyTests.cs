using PayLink.Application.Configuration;
using PayLink.Application.Fees;
using PayLink.Application.Wallets;
using PayLink.Domain;
using PayLink.Tests.TestSupport;
using Xunit;

namespace PayLink.Tests.Wallets;

public class WalletConcurrencyTests
{
    private static Money M(string text) => Money.Parse(text);

    // ---------- Hard Case #4: two payments at the same moment ----------
    [Fact]
    public async Task TwoSimultaneousPaymentsOnlyOneSucceeds()
    {
        for (var round = 0; round < 200; round++)
        {
            var rules = TestRules.Create();
            var wallets = new WalletService(rules, new FeeCalculator(rules), new ManualClock());
            var sara = wallets.RegisterCustomer("Sara");
            wallets.TopUp(sara, M("400.00"), "t");   // covers one 352.50 payment only

            var held = 0;
            var rejected = 0;
            using var start = new ManualResetEventSlim(false);

            void Attempt(string n)
            {
                start.Wait();   // both threads begin at the same moment
                var result = wallets.Hold(sara, "P" + n, M("350.00"), M("2.50"), "k" + n);
                if (result.Held) Interlocked.Increment(ref held);
                else Interlocked.Increment(ref rejected);
            }

            var first = Task.Run(() => Attempt("1"));
            var second = Task.Run(() => Attempt("2"));
            start.Set();
            await Task.WhenAll(first, second);

            Assert.Equal(1, held);
            Assert.Equal(1, rejected);
            Assert.Equal(M("47.50"), wallets.GetBalance(sara).Available);
            Assert.Equal(M("352.50"), wallets.GetBalance(sara).Held);
        }
    }

    [Fact]
    public async Task ManyThreadsNeverMakeTheBalanceNegative()
    {
        var rules = TestRules.Create();
        rules.Limits = rules.Limits with { DailyBasic = 50_000m };
        rules.Velocity = rules.Velocity with { MaxPayments = 1000 };
        var wallets = new WalletService(rules, new FeeCalculator(rules), new ManualClock());
        var sara = wallets.RegisterCustomer("Sara");
        wallets.TopUp(sara, M("1000.00"), "t");

        var held = 0;
        var tasks = Enumerable.Range(0, 40).Select(i => Task.Run(() =>
        {
            var result = wallets.Hold(sara, "P" + i, M("97.50"), M("2.50"), "k" + i);
            if (result.Held) Interlocked.Increment(ref held);
        })).ToArray();
        await Task.WhenAll(tasks);

        Assert.Equal(10, held);   // 10 x 100.00 = 1000.00; the rest are rejected
        Assert.Equal(Money.Zero, wallets.GetBalance(sara).Available);
        Assert.Equal(M("1000.00"), wallets.GetBalance(sara).Held);
    }
}
