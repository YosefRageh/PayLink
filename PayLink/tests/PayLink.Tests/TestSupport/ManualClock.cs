using PayLink.Application;

namespace PayLink.Tests.TestSupport;

/// <summary>Time only moves when the test moves it. Starts on 2026-11-15 at 12:00 UTC.</summary>
public sealed class ManualClock : IClock
{
    public DateTimeOffset UtcNow { get; private set; } = new(2026, 11, 15, 12, 0, 0, TimeSpan.Zero);

    public void Advance(TimeSpan time) => UtcNow += time;
}
