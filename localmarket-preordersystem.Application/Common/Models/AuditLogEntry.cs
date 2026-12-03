using localmarket_preordersystem.Domain.Entity;
using localmarket_preordersystem.Domain.ValueObject;

namespace localmarket_preordersystem.Application.Common.Models
{
    public sealed record AuditLogFilter(
        string? EntityName = null,
        int? EntityId = null,
        string? Action = null,
        int? UserId = null,
        bool SystemOnly = false,
        DateTime? FromUtc = null,
        DateTime? ToUtc = null);

    public sealed record AuditActor(int Id, string FirstName, string LastName, string Email, Role Role);

    public sealed record AuditLogEntry(Logs Log, AuditActor? Actor, string? EntityLabel);
}
