using localmarket_preordersystem.Application.Common.Models;

namespace localmarket_preordersystem.Application.Common.Interfaces;

public interface IGeocodingService
{
    Task<GeoPoint?> GeocodeAsync(string address, CancellationToken cancellationToken = default);
}
