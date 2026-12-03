using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using localmarket_preordersystem.Application.Common.Interfaces;
using localmarket_preordersystem.Domain.Entity;

namespace localmarket_preordersystem.Application.Common.Extensions
{
    public static class AuditJson
    {
        public static readonly JsonSerializerOptions Options = new()
        {
            Converters = { new JsonStringEnumConverter() },
            WriteIndented = false
        };

        public static string? Serialize(object? value) => value is null ? null : JsonSerializer.Serialize(value, Options);
    }

    public sealed class AuditChanges
    {
        public JsonObject Old { get; } = new();
        public JsonObject New { get; } = new();

        public bool HasChanges => Old.Count > 0 || New.Count > 0;

        public static AuditChanges Between(object before, object after, params string[] ignore)
        {
            var changes = new AuditChanges();
            var b = JsonSerializer.SerializeToNode(before, AuditJson.Options) as JsonObject ?? new JsonObject();
            var a = JsonSerializer.SerializeToNode(after, AuditJson.Options) as JsonObject ?? new JsonObject();

            var keys = b.Select(p => p.Key).Concat(a.Select(p => p.Key)).Distinct().Where(k => !ignore.Contains(k));
            foreach (var key in keys)
            {
                var bv = b[key];
                var av = a[key];
                if (JsonNode.DeepEquals(bv, av)) continue;
                changes.Old[key] = bv?.DeepClone();
                changes.New[key] = av?.DeepClone();
            }
            return changes;
        }

        public AuditChanges Field(string name, object? before, object? after)
        {
            var bv = JsonSerializer.SerializeToNode(before, AuditJson.Options);
            var av = JsonSerializer.SerializeToNode(after, AuditJson.Options);
            if (!JsonNode.DeepEquals(bv, av))
            {
                Old[name] = bv;
                New[name] = av;
            }
            return this;
        }

        public AuditChanges Note(string name, object? value)
        {
            if (value is string s && string.IsNullOrWhiteSpace(s)) return this;
            if (value is not null) New[name] = JsonSerializer.SerializeToNode(value, AuditJson.Options);
            return this;
        }
    }

    public static class AuditLogRepositoryExtensions
    {
        public static Task RecordAsync(
            this IAuditLogRepository repository,
            ICurrentUserService user,
            string action,
            string entityName,
            int entityId,
            object? oldValue,
            object? newValue,
            CancellationToken cancellationToken = default)
        {
            var log = Logs.Record(user.UserId, action, entityName, entityId, AuditJson.Serialize(oldValue), AuditJson.Serialize(newValue));
            return repository.AddAsync(log, cancellationToken);
        }

        public static async Task<bool> RecordChangesAsync(
            this IAuditLogRepository repository,
            ICurrentUserService user,
            string action,
            string entityName,
            int entityId,
            AuditChanges changes,
            CancellationToken cancellationToken = default)
        {
            if (!changes.HasChanges) return false;
            await repository.RecordAsync(user, action, entityName, entityId,
                changes.Old.Count > 0 ? changes.Old : null, changes.New, cancellationToken);
            return true;
        }

        public static Task RecordCreatedAsync(
            this IAuditLogRepository repository,
            ICurrentUserService user,
            string action,
            string entityName,
            Func<int> entityId,
            object? newValue,
            Func<int>? actorId = null,
            CancellationToken cancellationToken = default)
        {
            var log = Logs.RecordPending(actorId is null ? user.UserId : null, actorId, action, entityName, entityId, null, AuditJson.Serialize(newValue));
            return repository.AddAsync(log, cancellationToken);
        }
    }
}
