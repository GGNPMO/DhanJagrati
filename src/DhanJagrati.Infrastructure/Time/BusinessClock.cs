namespace DhanJagrati.Infrastructure.Time;

/// <summary>"Today" in the organisation's time zone (default India Standard Time), not the server's.</summary>
public sealed class BusinessClock(TimeProvider time, string timeZoneId) : IClock
{
    private readonly TimeZoneInfo _zone = ResolveZone(timeZoneId);

    public DateOnly Today => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(time.GetUtcNow(), _zone).DateTime);

    private static TimeZoneInfo ResolveZone(string id)
    {
        try { return TimeZoneInfo.FindSystemTimeZoneById(id); }
        catch (TimeZoneNotFoundException) { return TimeZoneInfo.Local; }
    }
}
