using localmarket_preordersystem.Application.Common.Models;
using localmarket_preordersystem.Domain.Entity;

namespace localmarket_preordersystem.Application.Common.Interfaces;

public interface IAuditLogRepository
{
    Task AddAsync(Logs log, CancellationToken cancellationToken = default);

    /// <summary>
    /// A napló egy oldala (legújabb elöl), adatbázis-szinten szűrve és lapozva. Minden bejegyzéshez
    /// a végrehajtó felhasználó és az érintett entitás olvasható neve is betöltődik (ha még létezik).
    /// </summary>
    Task<PagedList<AuditLogEntry>> ListAsync(AuditLogFilter filter, int page, int pageSize, CancellationToken cancellationToken = default);
}
