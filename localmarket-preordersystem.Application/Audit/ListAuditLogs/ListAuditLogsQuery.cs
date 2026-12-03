namespace localmarket_preordersystem.Application.Audit.ListAuditLogs;

public sealed record ListAuditLogsQuery(
    string? EntityName, int? EntityId, int Page = 1, int PageSize = 25,
    string? Action = null, int? UserId = null, bool System = false,
    DateOnly? From = null, DateOnly? To = null);
