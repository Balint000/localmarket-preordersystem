using localmarket_preordersystem.api.Contracts.Common;
using localmarket_preordersystem.api.Extensions;
using localmarket_preordersystem.Application.Audit.ListAuditLogs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace localmarket_preordersystem.api.Controllers;

[ApiController]
[Authorize(Policy = Policies.Manager)]
[Route("api/audit")]
public class AuditController : ControllerBase
{
    /// <summary>
    /// Auditnapló. Szűrők (mind opcionális): entityName + entityId (egy entitás története), action (műveletkód),
    /// userId (ki végezte), system=true (csak háttérfolyamat), from/to (helyi nap, yyyy-MM-dd, mindkettő zárt).
    /// A lapozás adatbázis-szinten történik; a válasz tartalmazza a végrehajtó nevét, az entitás olvasható nevét és
    /// a mezőnkénti változáslistát.
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] string? entityName, [FromQuery] int? entityId,
        [FromQuery(Name = "action")] string? actionCode, [FromQuery] int? userId, [FromQuery] bool system,
        [FromQuery] DateOnly? from, [FromQuery] DateOnly? to,
        [FromQuery] PageRequest paging, ListAuditLogsHandler handler, CancellationToken ct)
    {
        var page = await handler.HandleAsync(
            new ListAuditLogsQuery(entityName, entityId, paging.Page, paging.PageSize, actionCode, userId, system, from, to), ct);
        return Ok(new PagedResult<AuditLogDto>(page.Items, page.Total, paging.Page, paging.PageSize));
    }
}
