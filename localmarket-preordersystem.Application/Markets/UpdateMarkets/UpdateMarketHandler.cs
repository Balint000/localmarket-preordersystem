using localmarket_preordersystem.Application.Common.Exceptions;
using localmarket_preordersystem.Application.Common.Extensions;
using localmarket_preordersystem.Application.Common.Interfaces;
using localmarket_preordersystem.Application.Common.Validation;
using localmarket_preordersystem.Domain.Entity;
using localmarket_preordersystem.Domain.ValueObject;

namespace localmarket_preordersystem.Application.Markets.UpdateMarket
{
    /// <summary>Piac adatainak és nyitvatartási napjainak módosítása. Csak piacvezető; naplózott.</summary>
    public sealed class UpdateMarketHandler(IMarketRepository markets, IAuditLogRepository audit, IUnitOfWork uow, ICurrentUserService currentUser)
    {
        public async Task<MarketDto> HandleAsync(UpdateMarketCommand command, CancellationToken ct = default)
        {
            currentUser.RequireRole(Role.Admin);
            UpdateMarketValidator.Validate(command);

            var market = await markets.GetByIdAsync(command.MarketId, ct)
                ?? throw new NotFoundException($"Nem található piac: {command.MarketId}.");

            var before = MarketAudit.Snapshot(market);
            market.UpdateDetails(command.Name, command.Address);
            market.SetOpeningDays(command.OpeningDays);
            market.UpdateLocation(command.Latitude, command.Longitude);
            // a már meghirdetett, nyitvatartáson kívül eső idősávok megmaradnak, de nem foglalhatók (PickupSlot.IsBookable)
            market.SetOpeningHours(command.OpensAt ?? market.OpensAt, command.ClosesAt ?? market.ClosesAt);
            if (command.IsActive) market.Activate(); else market.Deactivate();

            // csak a ténylegesen módosult mezők kerülnek a naplóba (pl. "Zárás: 13:00 → 14:00")
            await audit.RecordChangesAsync(currentUser, "MarketUpdated", "Market", market.Id,
                AuditChanges.Between(before, MarketAudit.Snapshot(market)), ct);
            await uow.SaveChangesAsync(ct);
            return MarketDto.From(market);
        }
    }
}
