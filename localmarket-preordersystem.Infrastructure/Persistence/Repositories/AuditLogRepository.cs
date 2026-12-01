using System.Globalization;
using localmarket_preordersystem.Application.Common.Interfaces;
using localmarket_preordersystem.Application.Common.Models;
using localmarket_preordersystem.Domain.Entity;
using localmarket_preordersystem.Infrastructure.Persistence.Context;
using Microsoft.EntityFrameworkCore;

namespace localmarket_preordersystem.Infrastructure.Persistence.Repositories;

internal sealed class AuditLogRepository(MarketDbContext context) : IAuditLogRepository
{
    public async Task AddAsync(Logs log, CancellationToken cancellationToken = default)
        => await context.AuditLogs.AddAsync(log, cancellationToken);

    public async Task<PagedList<AuditLogEntry>> ListAsync(AuditLogFilter filter, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        var query = context.AuditLogs.AsNoTracking().AsQueryable();
        if (filter.EntityName is { } entityName) query = query.Where(l => l.EntityName == entityName);
        if (filter.EntityId is { } entityId) query = query.Where(l => l.EntityId == entityId);
        if (filter.Action is { } action) query = query.Where(l => l.Action == action);
        if (filter.SystemOnly) query = query.Where(l => l.UserId == null);
        else if (filter.UserId is { } userId) query = query.Where(l => l.UserId == userId);
        if (filter.FromUtc is { } from) query = query.Where(l => l.CreatedAt >= from);
        if (filter.ToUtc is { } to) query = query.Where(l => l.CreatedAt < to);

        var total = await query.CountAsync(cancellationToken);
        var logs = await query
            .OrderByDescending(l => l.CreatedAt).ThenByDescending(l => l.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        // Egy oldalnyi bejegyzéshez entitás-típusonként egy-egy kis lekérdezés tölti be a neveket (nincs N+1).
        var actorIds = logs.Where(l => l.UserId.HasValue).Select(l => l.UserId!.Value).Distinct().ToList();
        var actors = actorIds.Count == 0
            ? new Dictionary<int, AuditActor>()
            : await context.Users.AsNoTracking()
                .Where(u => actorIds.Contains(u.Id))
                .Select(u => new AuditActor(u.Id, u.FirstName, u.LastName, u.Email, u.Role))
                .ToDictionaryAsync(a => a.Id, cancellationToken);

        var labels = await LoadLabelsAsync(logs, cancellationToken);

        var items = logs.Select(l => new AuditLogEntry(
                l,
                l.UserId is { } uid && actors.TryGetValue(uid, out var actor) ? actor : null,
                labels.TryGetValue((l.EntityName, l.EntityId), out var label) ? label : null))
            .ToList();
        return new PagedList<AuditLogEntry>(items, total);
    }

    private async Task<Dictionary<(string, int), string>> LoadLabelsAsync(List<Logs> logs, CancellationToken ct)
    {
        var result = new Dictionary<(string, int), string>();
        List<int> Ids(string entity) => logs.Where(l => l.EntityName == entity).Select(l => l.EntityId).Distinct().ToList();

        void AddAll<T>(string entity, IEnumerable<T> rows, Func<T, int> id, Func<T, string> label)
        {
            foreach (var row in rows) result[(entity, id(row))] = label(row);
        }

        var ids = Ids("User");
        if (ids.Count > 0)
            AddAll("User", await context.Users.AsNoTracking().Where(u => ids.Contains(u.Id))
                .Select(u => new { u.Id, u.FirstName, u.LastName }).ToListAsync(ct),
                u => u.Id, u => $"{u.LastName} {u.FirstName}".Trim());

        var producerIds = Ids("Producer");
        if (producerIds.Count > 0)
            AddAll("Producer", await context.Producers.AsNoTracking().Where(p => producerIds.Contains(p.Id))
                .Select(p => new { p.Id, p.Name }).ToListAsync(ct), p => p.Id, p => p.Name);

        var productIds = Ids("Product");
        if (productIds.Count > 0)
            AddAll("Product", await context.Products.AsNoTracking().Where(p => productIds.Contains(p.Id))
                .Select(p => new { p.Id, p.Name, Producer = p.Producer.Name }).ToListAsync(ct),
                p => p.Id, p => $"{p.Name} ({p.Producer})");

        var marketIds = Ids("Market");
        if (marketIds.Count > 0)
            AddAll("Market", await context.Markets.AsNoTracking().Where(m => marketIds.Contains(m.Id))
                .Select(m => new { m.Id, m.Name }).ToListAsync(ct), m => m.Id, m => m.Name);

        var categoryIds = Ids("Category");
        if (categoryIds.Count > 0)
            AddAll("Category", await context.Categories.AsNoTracking().Where(c => categoryIds.Contains(c.Id))
                .Select(c => new { c.Id, c.Name }).ToListAsync(ct), c => c.Id, c => c.Name);

        var slotIds = Ids("PickupSlot");
        if (slotIds.Count > 0)
            AddAll("PickupSlot", await context.PickupSlots.AsNoTracking().Where(s => slotIds.Contains(s.Id))
                .Select(s => new { s.Id, s.Date, s.StartTime, s.EndTime, Producer = s.Producer.Name }).ToListAsync(ct),
                s => s.Id,
                s => string.Create(CultureInfo.InvariantCulture, $"{s.Date:yyyy.MM.dd.} {s.StartTime:HH:mm}–{s.EndTime:HH:mm} ({s.Producer})"));

        var orderIds = Ids("Order");
        if (orderIds.Count > 0)
            AddAll("Order", await context.Orders.AsNoTracking().Where(o => orderIds.Contains(o.Id))
                .Select(o => new { o.Id, o.User.FirstName, o.User.LastName, Producer = context.Producers.Where(p => p.Id == o.ProducerId).Select(p => p.Name).FirstOrDefault() })
                .ToListAsync(ct),
                o => o.Id, o => $"{o.LastName} {o.FirstName} – {o.Producer}".Trim(' ', '–'));

        return result;
    }
}
