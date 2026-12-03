namespace Betty.ConsoleApp.Tests.Helpers;

//a clock that always shows the same moment, for a player who lives in UTC
internal sealed class FixedTimeProvider : TimeProvider
{
    private readonly DateTimeOffset _now;

    public FixedTimeProvider(DateTimeOffset now)
    {
        _now = now;
    }

    public override TimeZoneInfo LocalTimeZone
    {
        get { return TimeZoneInfo.Utc; }
    }

    public override DateTimeOffset GetUtcNow()
    {
        return _now;
    }
}
