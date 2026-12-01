using localmarket_preordersystem.Domain.Entity;

namespace localmarket_preordersystem.Application.PickupSlots
{
    /// <summary>Az átvételi idősáv naplózott állapota (a nap dátumként, időpont nélkül).</summary>
    internal static class PickupSlotAudit
    {
        public static object Snapshot(PickupSlot s) => new
        {
            Date = DateOnly.FromDateTime(s.Date),
            s.StartTime,
            s.EndTime,
            s.Capacity,
            s.BookedCount
        };
    }
}
