using localmarket_preordersystem.Domain.ValueObject;

namespace localmarket_preordersystem.Application.Common.Models
{
    public sealed record UserAccessInfo(bool IsActive, Role Role, int? ProducerId);
}
