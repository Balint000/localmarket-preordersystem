using localmarket_preordersystem.Domain.Entity;
using localmarket_preordersystem.Domain.ValueObject;

namespace localmarket_preordersystem.Application.Common.Interfaces;

public interface IOrderRepository
{
    Task<Order?> GetByIdAsync(int id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Order>> ListByUserAsync(int userId, OrderStatus? status = null, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Order>> ListByProducerAsync(int producerId, OrderStatus? status = null, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Order>> ListByStatusAsync(OrderStatus status, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Order>> ListForPickingAsync(int? producerId, DateTime pickupDate, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Order>> ListPendingWithEndedSlotAsync(DateTime localNow, int take, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Order>> ListActiveContainingProductAsync(int productId, CancellationToken cancellationToken = default);
    Task<bool> AnyForPickupSlotAsync(int pickupSlotId, CancellationToken cancellationToken = default);
    Task AddAsync(Order order, CancellationToken cancellationToken = default);
}
