using localmarket_preordersystem.Domain.Entity;

namespace localmarket_preordersystem.Application.Products
{
    /// <summary>A termék naplózott, összevethető állapota (rendezett listákkal, hogy a sorrend ne okozzon hamis eltérést).</summary>
    internal static class ProductAudit
    {
        public static object Snapshot(Product p) => new
        {
            p.Name,
            p.Description,
            Categories = p.Categories.Select(c => c.Name).OrderBy(n => n, StringComparer.CurrentCulture).ToList(),
            Allergies = p.Allergies.OrderBy(a => a).Select(a => a.ToString()).ToList()
        };
    }
}
