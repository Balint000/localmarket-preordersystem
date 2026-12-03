using localmarket_preordersystem.Application.Common.Extensions;
using localmarket_preordersystem.Application.Common.Interfaces;
using localmarket_preordersystem.Application.Common.Models;
using localmarket_preordersystem.Application.Common.Validation;
using localmarket_preordersystem.Domain.ValueObject;

namespace localmarket_preordersystem.Application.Audit.ListAuditLogs;

/// <summary>
/// Az auditnapló lapozott, szűrhető listája (csak piacvezető). A lapozás és a szűrés az adatbázisban történik;
/// a bejegyzések a végrehajtó nevével, az entitás olvasható nevével és mezőnkénti változáslistával térnek vissza.
/// </summary>
public sealed class ListAuditLogsHandler(IAuditLogRepository audit, ICurrentUserService currentUser, TimeProvider time)
{
    public async Task<PagedList<AuditLogDto>> HandleAsync(ListAuditLogsQuery query, CancellationToken ct = default)
    {
        currentUser.RequireRole(Role.Admin);
        new ValidationBuilder()
            .Must(nameof(query.Page), query.Page >= 1, "Az oldalszám legalább 1.")
            .Must(nameof(query.PageSize), query.PageSize is >= 1 and <= 100, "Az oldalméret 1 és 100 között lehet.")
            .Must(nameof(query.EntityId), query.EntityId is null or > 0, "Érvénytelen entitás-azonosító.")
            .Must(nameof(query.To), query.From is null || query.To is null || query.From <= query.To, "Az időszak vége nem lehet korábbi a kezdeténél.")
            .Must(nameof(query.UserId), !(query.System && query.UserId is not null), "Rendszerbejegyzésekre szűrve felhasználó nem adható meg.")
            .ThrowIfInvalid();

        var zone = time.LocalTimeZone;
        var filter = new AuditLogFilter(
            EntityName: Blank(query.EntityName),
            EntityId: query.EntityId,
            Action: Blank(query.Action),
            UserId: query.UserId,
            SystemOnly: query.System,
            FromUtc: query.From is { } f ? ToUtc(f, zone) : null,
            ToUtc: query.To is { } t ? ToUtc(t.AddDays(1), zone) : null);

        var page = await audit.ListAsync(filter, query.Page, query.PageSize, ct);
        return new PagedList<AuditLogDto>(page.Items.Select(AuditLogDto.From).ToList(), page.Total);
    }

    private static string? Blank(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    private static DateTime ToUtc(DateOnly day, TimeZoneInfo zone)
        => TimeZoneInfo.ConvertTimeToUtc(day.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified), zone);
}
