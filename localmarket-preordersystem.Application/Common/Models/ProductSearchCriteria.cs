using localmarket_preordersystem.Domain.ValueObject;

namespace localmarket_preordersystem.Application.Common.Models
{
    public sealed record ProductSearchCriteria(
        string? Text = null,
        int? CategoryId = null,
        int? ProducerId = null,
        IReadOnlyCollection<Allergy>? ExcludeAllergies = null,
        int? MarketId = null);
}
