using System.Globalization;
using localmarket_preordersystem.Domain.Entity;
using localmarket_preordersystem.Domain.ValueObject;

namespace localmarket_preordersystem.Application.Orders
{
    internal static class OrderAudit
    {
        private static readonly NumberFormatInfo Hu = new() { NumberDecimalSeparator = ",", NumberGroupSeparator = " ", NumberGroupSizes = [3] };

        public static List<string> Items(Order order) => order.Items
            .OrderBy(i => i.ProductName, StringComparer.CurrentCulture)
            .Select(i => i.FulfilledQuantity == i.Quantity
                ? $"{i.ProductName}: {Qty(i.Quantity)} {Unit(i.Unit)}"
                : $"{i.ProductName}: {Qty(i.FulfilledQuantity)} / {Qty(i.Quantity)} {Unit(i.Unit)}")
            .ToList();

        public static object Placed(Order order, string? producerName) => new
        {
            order.Status,
            Producer = producerName,
            PickupDate = DateOnly.FromDateTime(order.PickupSlot.Date),
            PickupTime = $"{order.PickupSlot.StartTime:HH:mm}–{order.PickupSlot.EndTime:HH:mm}",
            Items = Items(order),
            order.TotalAmount,
            PaymentMethod = order.Payment?.Method
        };

        private static string Qty(decimal v) => v.ToString("0.##", Hu);

        private static string Unit(Units u) => u switch
        {
            Units.Piece => "db",
            Units.Kilogram => "kg",
            Units.Gram => "g",
            Units.Litre => "l",
            Units.Millilitre => "ml",
            Units.Decagram => "dkg",
            Units.Bundle => "csomag",
            Units.Box => "doboz",
            Units.Pack => "tálca/csomag",
            Units.Bottle => "üveg",
            Units.Jar => "befőttes üveg",
            Units.Bunch => "csokor",
            Units.Tray => "tálca",
            _ => u.ToString()
        };
    }
}
