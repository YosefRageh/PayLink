namespace PayLink.Application.Common;

public sealed class BillerRetryPolicy
{
    private static readonly TimeSpan[] RetryDelays =
    {
        TimeSpan.FromMinutes(1),
        TimeSpan.FromMinutes(5),
        TimeSpan.FromMinutes(15)
    };

    public BillerRetryPolicy(TimeSpan? requestTimeout = null)
    {
        RequestTimeout = requestTimeout ?? TimeSpan.FromSeconds(10);

        if (RequestTimeout <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(
                nameof(requestTimeout),
                "Request timeout must be positive.");
        }
    }

    public TimeSpan RequestTimeout { get; }

    public int MaxRetries => RetryDelays.Length;

    public int MaxAttempts => MaxRetries + 1;

    public TimeSpan GetDelay(int retryNumber)
    {
        if (retryNumber < 1 || retryNumber > RetryDelays.Length)
            throw new ArgumentOutOfRangeException(nameof(retryNumber));

        return RetryDelays[retryNumber - 1];
    }

    public IReadOnlyList<DateTimeOffset> GetRetrySchedule(
        DateTimeOffset unknownAtUtc)
    {
        var start = unknownAtUtc.ToUniversalTime();

        return RetryDelays
            .Select(delay => start.Add(delay))
            .ToArray();
    }
}