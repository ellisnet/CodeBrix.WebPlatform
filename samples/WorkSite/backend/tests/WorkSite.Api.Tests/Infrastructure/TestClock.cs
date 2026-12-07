using System;

namespace WorkSite.Api.Tests.Infrastructure;

/// <summary>
/// The clock the backend reads "now" from in the tests: the <see cref="TimeProvider"/> the factories
/// put in place of <see cref="TimeProvider.System"/>. It starts at midday UTC on <see cref="Today"/>
/// and runs at the wall clock's pace, so the server's UTC date is <see cref="Today"/> for the whole
/// run (twelve hours before it could change) while the hubs' tickers and timers still see time pass.
/// A test names dates relative to <see cref="Today"/> and gets exactly the server's answer, whenever
/// the run happens and even when it crosses midnight on the wall clock.
/// </summary>
/// <remarks>
/// Only the code that takes a <see cref="TimeProvider"/> reads this clock: the controllers' "today",
/// the hubs and the demo seed. Sign-in does not: access tokens, refresh sessions and cookie expiry
/// stay on the wall clock, because the token handler, the session store and the browser check them against it.
/// </remarks>
public sealed class TestClock : TimeProvider
{
    /// <summary>The server's UTC date in every test host.</summary>
    public static readonly DateOnly Today = new(2026, 12, 16);

    private readonly DateTimeOffset _start = new(Today.ToDateTime(new TimeOnly(12, 0)), TimeSpan.Zero);
    private readonly long _startedAt = TimeProvider.System.GetTimestamp();

    /// <inheritdoc />
    public override DateTimeOffset GetUtcNow() => _start + TimeProvider.System.GetElapsedTime(_startedAt);
}
