using localmarket_preordersystem.Domain.Exceptions;

namespace localmarket_preordersystem.Domain.Entity
{
    public class Logs
    {
        public int Id { get; set; }
        public int? UserId { get; set; }
        public string Action { get; set; } = string.Empty;      // pl. "OrderCancelled"
        public string EntityName { get; set; } = string.Empty;  // pl. "Order"
        public int EntityId { get; set; }
        public string? OldValue { get; set; }  // JSON snapshot
        public string? NewValue { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        // Új entitás naplózásakor az azonosító (és regisztrációnál a végrehajtó) csak a mentéskor születik meg.
        // Ezek nem leképezett mezők: a perzisztencia-réteg az első mentés után feloldja őket (ResolvePending).
        private Func<int>? _pendingEntityId;
        private Func<int>? _pendingUserId;

        private Logs()
        {
            // EF Core-nak kell
        }

        /// <summary>Igaz, ha a bejegyzés még egy frissen létrehozott (azonosító nélküli) entitásra vár.</summary>
        public bool IsPending() => _pendingEntityId is not null || _pendingUserId is not null;

        /// <summary>
        /// A mentés után kiosztott azonosítók átvétele. Igazat ad, ha bármi változott. A feloldó megmarad,
        /// így egy újrapróbált (visszagörgetett, majd újra futtatott) mentésnél is a friss azonosító kerül be.
        /// </summary>
        public bool ResolvePending()
        {
            var changed = false;
            if (_pendingEntityId is not null)
            {
                var id = _pendingEntityId();
                changed |= id != EntityId;
                EntityId = id;
            }
            if (_pendingUserId is not null)
            {
                int? id = _pendingUserId();
                changed |= id != UserId;
                UserId = id;
            }
            return changed;
        }

        /// <summary>
        /// Napló egy most létrehozott entitásról, amelynek az azonosítója a mentéskor születik meg.
        /// A <paramref name="userId"/> helyett megadható egy szintén most létrejövő felhasználó (regisztráció).
        /// </summary>
        public static Logs RecordPending(int? userId, Func<int>? pendingUserId, string action, string entityName, Func<int> entityId, string? oldValue, string? newValue)
        {
            ArgumentNullException.ThrowIfNull(entityId);
            var log = Record(userId, action, entityName, 0, oldValue, newValue);
            log._pendingEntityId = entityId;
            log._pendingUserId = pendingUserId;
            return log;
        }

        public static Logs Record(int? userId, string action, string entityName, int entityId, string? oldValue, string? newValue)
        {
            if (string.IsNullOrWhiteSpace(action))
                throw new DomainException("A napló akció megnevezése kötelező.");
            if (string.IsNullOrWhiteSpace(entityName))
                throw new DomainException("A napló entitás-neve kötelező.");

            return new Logs
            {
                UserId = userId,
                Action = action,
                EntityName = entityName,
                EntityId = entityId,
                OldValue = oldValue,
                NewValue = newValue,
                CreatedAt = DateTime.UtcNow
            };
        }
    }
}
