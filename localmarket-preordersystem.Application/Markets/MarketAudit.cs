using localmarket_preordersystem.Domain.Entity;

namespace localmarket_preordersystem.Application.Markets
{
    /// <summary>A piac naplózott, összevethető állapota (a nyitvatartási napok hétfőtől rendezve).</summary>
    internal static class MarketAudit
    {
        public static object Snapshot(Market m) => new
        {
            m.Name,
            m.Address,
            OpeningDays = m.OpeningDays.OrderBy(d => ((int)d + 6) % 7).Select(d => d.ToString()).ToList(),
            m.OpensAt,
            m.ClosesAt,
            m.Latitude,
            m.Longitude,
            m.IsActive
        };
    }
}
