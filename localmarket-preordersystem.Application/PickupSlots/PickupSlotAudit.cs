using localmarket_preordersystem.Domain.Entity;

namespace localmarket_preordersystem.Application.PickupSlots
{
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
