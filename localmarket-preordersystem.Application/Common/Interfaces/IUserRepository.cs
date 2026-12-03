using localmarket_preordersystem.Application.Common.Models;
using localmarket_preordersystem.Domain.Entity;
using localmarket_preordersystem.Domain.ValueObject;

namespace localmarket_preordersystem.Application.Common.Interfaces
{
    public interface IUserRepository
    {
        Task<User?> GetByIdAsync(int id, CancellationToken cancellationToken = default);

        Task<UserAccessInfo?> GetAccessInfoAsync(int id, CancellationToken cancellationToken = default);

        Task<int> CountActiveAdminsAsync(CancellationToken cancellationToken = default);
        Task<User?> GetByEmailAsync(string email, CancellationToken cancellationToken = default);
        Task<bool> EmailExistsAsync(string email, CancellationToken cancellationToken = default);
        Task<IReadOnlyList<User>> ListAsync(Role? role = null, bool? isActive = null, string? search = null, CancellationToken cancellationToken = default);
        Task AddAsync(User user, CancellationToken cancellationToken = default);
    }
}
