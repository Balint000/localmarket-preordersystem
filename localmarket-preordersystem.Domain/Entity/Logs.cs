using localmarket_preordersystem.Domain.Exceptions;

namespace localmarket_preordersystem.Domain.Entity
{
    public class Logs
    {
        public int Id { get; set; }
        public int? UserId { get; set; }
        public string Action { get; set; } = string.Empty;
        public string EntityName { get; set; } = string.Empty;
        public int EntityId { get; set; }
        public string? OldValue { get; set; }
        public string? NewValue { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        private Func<int>? _pendingEntityId;
        private Func<int>? _pendingUserId;

        private Logs()
        {
        }

        public bool IsPending() => _pendingEntityId is not null || _pendingUserId is not null;

        // A feloldó megmarad, hogy újrapróbált mentésnél is a friss azonosító kerüljön be.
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
