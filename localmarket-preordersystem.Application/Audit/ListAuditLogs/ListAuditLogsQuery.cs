namespace localmarket_preordersystem.Application.Audit.ListAuditLogs;

/// <param name="From">Helyi naptári nap (zárt); a szerver időzónájában értelmezve.</param>
/// <param name="To">Helyi naptári nap (zárt, a teljes nap beleszámít).</param>
/// <param name="System">Igaz: csak a rendszer (felhasználó nélküli háttérfolyamat) bejegyzései.</param>
public sealed record ListAuditLogsQuery(
    string? EntityName, int? EntityId, int Page = 1, int PageSize = 25,
    string? Action = null, int? UserId = null, bool System = false,
    DateOnly? From = null, DateOnly? To = null);
