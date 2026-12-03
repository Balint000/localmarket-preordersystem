using localmarket_preordersystem.Application.Common.Models;
using localmarket_preordersystem.Domain.Entity;

namespace localmarket_preordersystem.Application.Common.Interfaces;

public interface IAuditLogRepository
{
    Task AddAsync(Logs log, CancellationToken cancellationToken = default);

    Task<PagedList<AuditLogEntry>> ListAsync(AuditLogFilter filter, int page, int pageSize, CancellationToken cancellationToken = default);
}
