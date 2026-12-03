namespace localmarket_preordersystem.Application.Common.Time
{
    public sealed class ZonedTimeProvider(TimeZoneInfo zone) : TimeProvider
    {
        public override TimeZoneInfo LocalTimeZone { get; } = zone;

        public static ZonedTimeProvider Create(string? timeZoneId)
        {
            if (!string.IsNullOrWhiteSpace(timeZoneId))
            {
                try
                {
                    return new ZonedTimeProvider(TimeZoneInfo.FindSystemTimeZoneById(timeZoneId));
                }
                catch (Exception ex) when (ex is TimeZoneNotFoundException or InvalidTimeZoneException)
                {
                }
            }
            return new ZonedTimeProvider(TimeZoneInfo.Local);
        }
    }
}
