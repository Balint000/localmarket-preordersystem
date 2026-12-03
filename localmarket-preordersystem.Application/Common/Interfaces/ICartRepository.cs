using CartEntity = localmarket_preordersystem.Domain.Entity.Cart;

namespace localmarket_preordersystem.Application.Common.Interfaces;

public interface ICartRepository
{
    Task<CartEntity?> GetByUserIdAsync(int userId, CancellationToken cancellationToken = default);
    Task AddAsync(CartEntity cart, CancellationToken cancellationToken = default);
    Task RemoveItemsForProductAsync(int productId, CancellationToken cancellationToken = default);
}
