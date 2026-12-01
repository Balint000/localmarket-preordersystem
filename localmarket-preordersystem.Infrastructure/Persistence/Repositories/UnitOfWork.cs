using localmarket_preordersystem.Application.Common.Exceptions;
using localmarket_preordersystem.Application.Common.Interfaces;
using localmarket_preordersystem.Domain.Entity;
using localmarket_preordersystem.Infrastructure.Persistence.Context;
using Microsoft.EntityFrameworkCore;

namespace localmarket_preordersystem.Infrastructure.Persistence.Repositories;

internal sealed class UnitOfWork(MarketDbContext context) : IUnitOfWork
{
    public async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        // Új entitásról szóló naplóbejegyzés: az entitás azonosítója csak az INSERT után ismert.
        var pending = context.ChangeTracker.Entries<Logs>()
            .Where(e => e.State == EntityState.Added && e.Entity.IsPending())
            .Select(e => e.Entity)
            .ToList();

        if (pending.Count == 0)
            return await SaveAsync(acceptAllChangesOnSuccess: true, cancellationToken);

        if (!context.Database.IsRelational())
        {
            // nem relációs (pl. memóriabeli) szolgáltatónál: mentés, azonosítók átvétele, újabb mentés
            var first = await SaveAsync(acceptAllChangesOnSuccess: true, cancellationToken);
            pending.ForEach(l => l.ResolvePending());
            return first + await SaveAsync(acceptAllChangesOnSuccess: true, cancellationToken);
        }

        if (context.Database.CurrentTransaction is not null)
        {
            var written = await SaveAndFillPendingAsync(pending, cancellationToken);
            context.ChangeTracker.AcceptAllChanges();
            return written;
        }

        // Az entitás, a napló és a napló azonosítójának kitöltése EGY tranzakció: nem maradhat napló nélküli
        // létrehozás, sem 0-s azonosítójú bejegyzés. EnableRetryOnFailure mellett a saját tranzakciót a
        // végrehajtási stratégián belül kell nyitni; a változásokat csak a commit után fogadjuk el, így egy
        // újrapróbálkozás a teljes mentést megismétli (EF Core ajánlott mintája).
        var strategy = context.Database.CreateExecutionStrategy();
        var result = await strategy.ExecuteAsync(async ct =>
        {
            await using var transaction = await context.Database.BeginTransactionAsync(ct);
            var written = await SaveAndFillPendingAsync(pending, ct);
            await transaction.CommitAsync(ct);
            return written;
        }, cancellationToken);
        context.ChangeTracker.AcceptAllChanges();
        return result;
    }

    private async Task<int> SaveAndFillPendingAsync(List<Logs> pending, CancellationToken ct)
    {
        var written = await SaveAsync(acceptAllChangesOnSuccess: false, ct);
        foreach (var log in pending)
        {
            log.ResolvePending();
            var logId = log.Id;
            var entityId = log.EntityId;
            var userId = log.UserId;
            // közvetlen UPDATE: a követett példányok "Added" állapotban maradnak a commitig
            await context.AuditLogs
                .Where(l => l.Id == logId)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(l => l.EntityId, entityId)
                    .SetProperty(l => l.UserId, userId), ct);
        }
        return written;
    }

    private async Task<int> SaveAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken)
    {
        try
        {
            return await context.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ConcurrencyConflictException(
                "Az adatot időközben más módosította (készlet vagy átvételi időpont). Próbáld újra.");
        }
    }
}
