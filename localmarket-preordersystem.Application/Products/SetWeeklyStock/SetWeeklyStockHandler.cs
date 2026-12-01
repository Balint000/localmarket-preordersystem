using localmarket_preordersystem.Application.Common.Exceptions;
using localmarket_preordersystem.Application.Common.Extensions;
using localmarket_preordersystem.Application.Common.Interfaces;
using localmarket_preordersystem.Application.Common.Models;
using localmarket_preordersystem.Application.Common.Validation;
using localmarket_preordersystem.Domain.Entity;
using localmarket_preordersystem.Domain.ValueObject;
using localmarket_preordersystem.Application.Categories;

namespace localmarket_preordersystem.Application.Products.SetWeeklyStock
{
    public sealed class SetWeeklyStockHandler(
        IProductRepository products,
        IAuditLogRepository audit,
        IUnitOfWork uow,
        ICurrentUserService currentUser,
        TimeProvider time)
    {
        public async Task<ProductDto> HandleAsync(SetWeeklyStockCommand command, CancellationToken ct = default)
        {
            var producerId = currentUser.RequireProducerId();
            SetWeeklyStockValidator.Validate(command);

            var today = time.GetLocalNow().DateTime;
            if (ProductStock.GetWeekStart(command.WeekDate) < ProductStock.GetWeekStart(today))
                throw new ValidationException(new Dictionary<string, string[]>
                {
                    [nameof(command.WeekDate)] = new[] { "Múltbeli hétre nem rögzíthető kínálat." }
                });

            var product = await products.GetByIdAsync(command.ProductId, ct)
                ?? throw new NotFoundException($"Nem található termék: {command.ProductId}.");
            if (product.ProducerId != producerId)
                throw new ForbiddenAccessException("Csak a saját terméked kínálatát módosíthatod.");

            var existing = product.GetStockForWeek(command.WeekDate);
            var before = existing is null ? null : StockSnapshot(existing);

            if (existing is null)
                product.AddWeeklyStock(command.WeekDate, command.Quantity, command.Unit, command.UnitPrice);
            else
                product.UpdateWeeklyStock(command.WeekDate, command.Quantity, command.Unit, command.UnitPrice);

            var stock = product.GetStockForWeek(command.WeekDate)!;
            var week = DateOnly.FromDateTime(stock.WeekStartDate);
            if (before is null)
                await audit.RecordAsync(currentUser, "WeeklyStockCreated", "Product", product.Id, null,
                    new { Week = week, stock.Quantity, Unit = stock.Unit.ToString(), stock.UnitPrice }, ct);
            else
            {
                var diff = AuditChanges.Between(before, StockSnapshot(stock));
                if (diff.HasChanges) // a hét csak kísérő adat; változás nélküli mentés nem kerül a naplóba
                    await audit.RecordChangesAsync(currentUser, "WeeklyStockUpdated", "Product", product.Id, diff.Note("Week", week), ct);
            }
            await uow.SaveChangesAsync(ct);
            return ProductDto.From(product, today);
        }

        // a foglalt/elérhető mennyiség származtatott érték, nem az árus módosítása — ezért nem része a különbségnek
        private static object StockSnapshot(ProductStock s) => new { s.Quantity, Unit = s.Unit.ToString(), s.UnitPrice };
    }
}
