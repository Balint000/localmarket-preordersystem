using localmarket_preordersystem.Application.Common.Models;

namespace localmarket_preordersystem.Application.Common.Interfaces
{
    public interface IWeatherService
    {
        Task<DailyForecast?> GetDailyForecastAsync(double latitude, double longitude, DateTime date, CancellationToken cancellationToken = default);
    }
}
