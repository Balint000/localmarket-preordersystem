namespace localmarket_preordersystem.Application.Common.Models
{
    public sealed record PagedList<T>(IReadOnlyList<T> Items, int Total);
}
