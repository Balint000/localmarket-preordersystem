using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using localmarket_preordersystem.Application.Common.Interfaces;
using localmarket_preordersystem.Domain.Entity;

namespace localmarket_preordersystem.Application.Common.Extensions
{
    /// <summary>A napló JSON-formátuma: enumok névvel, tömör írás. Az olvasó oldal (ListAuditLogs) is ezt feltételezi.</summary>
    public static class AuditJson
    {
        public static readonly JsonSerializerOptions Options = new()
        {
            Converters = { new JsonStringEnumConverter() },
            WriteIndented = false
        };

        public static string? Serialize(object? value) => value is null ? null : JsonSerializer.Serialize(value, Options);
    }

    /// <summary>
    /// Mezőszintű különbség két állapot között: csak a ténylegesen megváltozott mezők kerülnek a naplóba,
    /// így a piacvezető egy pillantással látja, mi módosult (pl. "Telefonszám: 0630… → 0670…").
    /// </summary>
    public sealed class AuditChanges
    {
        public JsonObject Old { get; } = new();
        public JsonObject New { get; } = new();

        /// <summary>Van-e bármilyen eltérés (vagy hozzáadott kísérő adat).</summary>
        public bool HasChanges => Old.Count > 0 || New.Count > 0;

        /// <summary>
        /// Két pillanatkép (DTO vagy névtelen objektum) összevetése mezőnként. A <paramref name="ignore"/> mezőit
        /// (pl. származtatott értékek) kihagyja. A tömbök sorrendje számít, ezért a hívó rendezve adja át őket.
        /// </summary>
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

        /// <summary>Egyetlen mező változása (ha a két érték egyezik, nem kerül be).</summary>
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

        /// <summary>Kísérő adat (pl. indoklás), amely nem "régi → új" változás, csak az új oldalon jelenik meg.</summary>
        public AuditChanges Note(string name, object? value)
        {
            if (value is string s && string.IsNullOrWhiteSpace(s)) return this;
            if (value is not null) New[name] = JsonSerializer.SerializeToNode(value, AuditJson.Options);
            return this;
        }
    }

    public static class AuditLogRepositoryExtensions
    {
        /// <summary>Kritikus változás naplózása; az értékek JSON-ként kerülnek a jsonb oszlopba. A mentést a hívó végzi.</summary>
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

        /// <summary>
        /// Módosítás naplózása mezőszintű különbséggel. Ha semmi nem változott, nem keletkezik bejegyzés
        /// (a "mentés változtatás nélkül" nem zajt termel a naplóban). Igazat ad, ha rögzített.
        /// </summary>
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

        /// <summary>
        /// Új entitás létrehozásának naplózása MÉG a mentés előtt. Az azonosítót a perzisztencia-réteg a mentés után
        /// tölti ki ugyanabban a tranzakcióban, így a létrehozás és a naplóbejegyzés csak együtt sikerülhet.
        /// Regisztrációnál a <paramref name="actorId"/> a most létrejövő felhasználó.
        /// </summary>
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
