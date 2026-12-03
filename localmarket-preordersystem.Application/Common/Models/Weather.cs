namespace localmarket_preordersystem.Application.Common.Models
{
    public sealed record DailyForecast(
        DateTime Date,
        double TemperatureMinC,
        double TemperatureMaxC,
        double PrecipitationMm,
        int WeatherCode);
}
