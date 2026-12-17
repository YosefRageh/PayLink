using PayLink.Application.Common;

namespace PayLink.Tests.Application;

public class BillerRetryPolicyTests
{
    [Fact]
    public void Policy_ShouldUseTenSecondTimeoutAndThreeRetries()
    {
        var policy = new BillerRetryPolicy();

        Assert.Equal(TimeSpan.FromSeconds(10), policy.RequestTimeout);
        Assert.Equal(3, policy.MaxRetries);
        Assert.Equal(4, policy.MaxAttempts);
    }

    [Fact]
    public void Policy_ShouldCalculateRetrySchedule()
    {
        var policy = new BillerRetryPolicy();
        var start = new DateTimeOffset(
            2026, 12, 17, 12, 0, 0, TimeSpan.Zero);

        var schedule = policy.GetRetrySchedule(start);

        Assert.Equal(3, schedule.Count);
        Assert.Equal(start.AddMinutes(1), schedule[0]);
        Assert.Equal(start.AddMinutes(5), schedule[1]);
        Assert.Equal(start.AddMinutes(15), schedule[2]);
    }

    [Fact]
    public void Policy_ShouldRejectInvalidRetryNumber()
    {
        var policy = new BillerRetryPolicy();

        Assert.Throws<ArgumentOutOfRangeException>(
            () => policy.GetDelay(0));

        Assert.Throws<ArgumentOutOfRangeException>(
            () => policy.GetDelay(4));
    }
}