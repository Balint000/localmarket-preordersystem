using localmarket_preordersystem.Domain.Entity;
using localmarket_preordersystem.Domain.ValueObject;

namespace localmarket_preordersystem.Application.Common.Models
{
    /// <summary>
    /// Naplószűrő. Az időhatárok UTC-ben értendők (<see cref="FromUtc"/> zárt, <see cref="ToUtc"/> nyitott).
    /// A <see cref="SystemOnly"/> a felhasználó nélküli (háttérfolyamat által végzett) műveleteket adja.
    /// </summary>
    public sealed record AuditLogFilter(
        string? EntityName = null,
        int? EntityId = null,
        string? Action = null,
        int? UserId = null,
        bool SystemOnly = false,
        DateTime? FromUtc = null,
        DateTime? ToUtc = null);

    /// <summary>A naplóbejegyzést végző felhasználó a lekérdezés pillanatában.</summary>
    public sealed record AuditActor(int Id, string FirstName, string LastName, string Email, Role Role);

    /// <summary>Naplóbejegyzés a végrehajtóval és az érintett entitás olvasható nevével (null, ha az entitás már nem létezik).</summary>
    public sealed record AuditLogEntry(Logs Log, AuditActor? Actor, string? EntityLabel);
}
