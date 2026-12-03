using System.Globalization;

namespace localmarket_preordersystem.Models;

/// <summary>A művelet jellege — a napló jelölőszínét adja (a szöveg mindig mellette van, nem csak a szín hordozza).</summary>
public enum AuditKind { Create, Update, Flow, Good, Bad }

public sealed record AuditActionInfo(string Code, string Label, string Entity, AuditKind Kind);

/// <summary>Az auditnapló kódjainak (művelet, entitás, mező, érték) magyar, emberi megjelenítése. Csak megjelenítés.</summary>
public static class AuditLabels
{
    /// <summary>Az entitás-típusok a szűrő sorrendjében: kulcs, egyes szám, a szűrő címkéje.</summary>
    public static readonly (string Key, string Singular, string Filter)[] Entities =
    [
        ("Order", "rendelés", "Rendelések"),
        ("Product", "termék", "Termékek"),
        ("Producer", "árus", "Árusok"),
        ("User", "felhasználó", "Fiókok"),
        ("Market", "piac", "Piacok"),
        ("Category", "kategória", "Kategóriák"),
        ("PickupSlot", "átvételi idősáv", "Idősávok"),
    ];

    public static readonly AuditActionInfo[] Actions =
    [
        new("OrderPlaced", "Rendelés leadva", "Order", AuditKind.Create),
        new("OrderAccepted", "Rendelés elfogadva", "Order", AuditKind.Flow),
        new("OrderPartiallyFulfilled", "Rendelés részben elfogadva", "Order", AuditKind.Flow),
        new("OrderReady", "Átvehetőnek jelölve", "Order", AuditKind.Flow),
        new("OrderPickedUp", "Rendelés átvéve", "Order", AuditKind.Good),
        new("OrderNotPickedUp", "Nem vették át", "Order", AuditKind.Bad),
        new("OrderDisputed", "Rendelés vitatva", "Order", AuditKind.Bad),
        new("DisputeResolved", "Vita lezárva", "Order", AuditKind.Flow),
        new("OrderRejected", "Rendelés elutasítva", "Order", AuditKind.Bad),
        new("OrderCancelled", "Rendelés lemondva", "Order", AuditKind.Bad),
        new("OrderExpired", "Lejárt, nem igazolták vissza", "Order", AuditKind.Bad),

        new("ProductCreated", "Új termék", "Product", AuditKind.Create),
        new("ProductUpdated", "Termékadatok módosítva", "Product", AuditKind.Update),
        new("ProductImageSet", "Termékkép feltöltve", "Product", AuditKind.Update),
        new("ProductImageRemoved", "Termékkép törölve", "Product", AuditKind.Update),
        new("WeeklyStockCreated", "Heti kínálat megadva", "Product", AuditKind.Create),
        new("WeeklyStockUpdated", "Heti kínálat módosítva", "Product", AuditKind.Update),
        new("ProductArchived", "Termék archiválva", "Product", AuditKind.Bad),
        new("ProductDeleted", "Termék törölve", "Product", AuditKind.Bad),

        new("ProducerRegistered", "Árus regisztrált", "Producer", AuditKind.Create),
        new("ProducerUpdated", "Árus adatai módosítva", "Producer", AuditKind.Update),
        new("ProducerApproved", "Árus jóváhagyva", "Producer", AuditKind.Good),
        new("ProducerRejected", "Árus elutasítva", "Producer", AuditKind.Bad),
        new("ProducerStallAssigned", "Stand kiosztva", "Producer", AuditKind.Update),
        new("ProducerStallUnassigned", "Stand elvéve", "Producer", AuditKind.Bad),

        new("UserRegistered", "Új fiók", "User", AuditKind.Create),
        new("UserProfileUpdated", "Profil módosítva", "User", AuditKind.Update),
        new("UserEmailChanged", "E-mail cím módosítva", "User", AuditKind.Update),
        new("UserPasswordChanged", "Jelszó módosítva", "User", AuditKind.Update),
        new("UserActivated", "Fiók engedélyezve", "User", AuditKind.Good),
        new("UserDeactivated", "Fiók letiltva", "User", AuditKind.Bad),

        new("MarketCreated", "Új piac", "Market", AuditKind.Create),
        new("MarketUpdated", "Piac adatai módosítva", "Market", AuditKind.Update),
        new("MarketLayoutUpdated", "Piac elrendezése módosítva", "Market", AuditKind.Update),

        new("CategoryCreated", "Új kategória", "Category", AuditKind.Create),
        new("CategoryUpdated", "Kategória módosítva", "Category", AuditKind.Update),
        new("CategoryDeleted", "Kategória törölve", "Category", AuditKind.Bad),

        new("PickupSlotCreated", "Átvételi idősáv meghirdetve", "PickupSlot", AuditKind.Create),
        new("PickupSlotUpdated", "Átvételi idősáv módosítva", "PickupSlot", AuditKind.Update),
        new("PickupSlotDeleted", "Átvételi idősáv törölve", "PickupSlot", AuditKind.Bad),
    ];

    private static readonly Dictionary<string, AuditActionInfo> ByCode = Actions.ToDictionary(a => a.Code);

    public static AuditActionInfo Action(string code)
        => ByCode.TryGetValue(code, out var a) ? a : new AuditActionInfo(code, code, "", AuditKind.Update);

    public static string EntitySingular(string key)
        => Entities.FirstOrDefault(e => e.Key == key).Singular ?? key;

    public static string EntityFilter(string key)
        => Entities.FirstOrDefault(e => e.Key == key).Filter ?? key;

    public static string KindClass(AuditKind k) => k switch
    {
        AuditKind.Create => "is-create",
        AuditKind.Flow => "is-flow",
        AuditKind.Good => "is-good",
        AuditKind.Bad => "is-bad",
        _ => "is-update"
    };

    private static readonly Dictionary<string, string> Fields = new()
    {
        ["Name"] = "Név", ["Description"] = "Leírás",
        ["LastName"] = "Vezetéknév", ["FirstName"] = "Keresztnév", ["PhoneNumber"] = "Telefonszám",
        ["Email"] = "E-mail cím", ["Role"] = "Szerepkör", ["IsActive"] = "Aktív",
        ["Status"] = "Állapot", ["RejectionReason"] = "Indoklás", ["DisputeNote"] = "Vita / megjegyzés", ["Reason"] = "Indoklás",
        ["CancelledBy"] = "Lemondta", ["Items"] = "Tételek", ["TotalAmount"] = "Végösszeg",
        ["Producer"] = "Árus", ["ProducerId"] = "Árus", ["PickupDate"] = "Átvétel napja", ["PickupTime"] = "Átvételi idősáv",
        ["PaymentMethod"] = "Fizetési mód", ["Categories"] = "Kategóriák", ["Allergies"] = "Allergének", ["HasImage"] = "Termékkép",
        ["Week"] = "Hét", ["WeekStartDate"] = "Hét", ["Quantity"] = "Mennyiség", ["Unit"] = "Mértékegység", ["UnitPrice"] = "Egységár",
        ["ReservedQuantity"] = "Lefoglalva", ["AvailableQuantity"] = "Szabad mennyiség", ["OrderStep"] = "Rendelési lépték",
        ["Address"] = "Cím", ["OpeningDays"] = "Nyitvatartási napok", ["OpensAt"] = "Nyitás", ["ClosesAt"] = "Zárás",
        ["Latitude"] = "Földrajzi szélesség", ["Longitude"] = "Földrajzi hosszúság",
        ["Columns"] = "Oszlopok", ["Rows"] = "Sorok", ["Stalls"] = "Standok száma", ["Unassigned"] = "Stand nélkül maradt",
        ["StallNumber"] = "Stand", ["SwappedWith"] = "Csere ezzel az árussal", ["Market"] = "Piac", ["MarketId"] = "Piac", ["MarketName"] = "Piac",
        ["Date"] = "Nap", ["StartTime"] = "Kezdés", ["EndTime"] = "Vége", ["Capacity"] = "Kapacitás", ["BookedCount"] = "Foglalt helyek",
        ["FreeCapacity"] = "Szabad helyek", ["IsBookable"] = "Foglalható", ["RegisteredAt"] = "Regisztrált",
        ["Archived"] = "Archiválva (volt rendelése)", ["CancelledOrders"] = "Lemondott rendelések", ["Id"] = "Azonosító", ["Value"] = "Érték",
    };

    /// <summary>Mezőnév magyarul; beágyazott mezőnél ("Layout.Columns") az utolsó tagot fordítja.</summary>
    public static string Field(string field)
    {
        if (Fields.TryGetValue(field, out var label)) return label;
        var last = field.Split('.').Last();
        return Fields.TryGetValue(last, out label) ? label : field;
    }

    private const string Separator = "; "; // a szerver így fűzi össze a tömböket (a vessző a tizedesjel miatt foglalt)

    /// <summary>Egy naplózott érték olvasható alakja. Null/üres esetén null (a felület "nincs megadva"-t ír).</summary>
    public static string? Value(string entity, string field, string? raw)
    {
        if (string.IsNullOrEmpty(raw)) return null;
        var key = field.Split('.').Last();

        return key switch
        {
            "Status" when entity == "Producer" => Labels.ProducerStatus(raw),
            "Status" => Labels.OrderStatus(raw),
            "Role" or "CancelledBy" => Labels.Role(raw),
            "OpeningDays" => Map(raw, Labels.Day),
            "Allergies" => Map(raw, Labels.Allergy),
            "Unit" => Labels.Unit(raw),
            "PaymentMethod" => Labels.Payment(raw),
            "HasImage" => raw == "true" ? "van" : "nincs",
            "IsActive" => raw == "true" ? "igen" : "nem",
            "TotalAmount" or "UnitPrice" => Number(raw) is { } m ? Labels.Money(m) : raw,
            "Quantity" or "ReservedQuantity" or "AvailableQuantity" or "OrderStep" => Number(raw) is { } q ? Labels.Qty(q) : raw,
            "OpensAt" or "ClosesAt" or "StartTime" or "EndTime" => TimeOnly.TryParse(raw, CultureInfo.InvariantCulture, out var t) ? Labels.Time(t) : raw,
            "Date" or "PickupDate" or "Week" or "WeekStartDate" or "RegisteredAt" => DateText(raw),
            "StallNumber" => raw == "0" ? "nincs stand" : raw + ".",
            "CancelledOrders" or "SwappedWith" or "ProducerId" => Map(raw, id => "#" + id),
            _ when raw is "true" => "igen",
            _ when raw is "false" => "nem",
            _ => raw.Replace(Separator, ", ")
        };
    }

    /// <summary>Lista-értékű mező ("Tételek"): soronként jelenítjük meg.</summary>
    public static bool IsList(string field) => field.Split('.').Last() is "Items" or "Unassigned";

    public static IReadOnlyList<string> Lines(string? raw)
        => string.IsNullOrEmpty(raw) ? [] : raw.Split(Separator, StringSplitOptions.RemoveEmptyEntries);

    private static string Map(string raw, Func<string, string> map)
        => string.Join(", ", raw.Split(Separator, StringSplitOptions.RemoveEmptyEntries).Select(map));

    private static decimal? Number(string raw)
        => decimal.TryParse(raw, NumberStyles.Number, CultureInfo.InvariantCulture, out var d) ? d : null;

    private static string DateText(string raw)
    {
        if (DateOnly.TryParseExact(raw, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d))
            return Labels.Date(d.ToDateTime(TimeOnly.MinValue));
        if (DateTime.TryParse(raw, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var dt))
            return dt.TimeOfDay == TimeSpan.Zero ? Labels.Date(dt) : Labels.DateTimeText(dt.Kind == DateTimeKind.Utc ? dt.ToLocalTime() : dt);
        return raw;
    }

    /// <summary>A végrehajtó rövid leírása: "Kiss Anna" + szerepkör; rendszerfolyamatnál "Rendszer".</summary>
    public static string ActorRole(AuditActorInfo? actor, int? userId)
        => actor is not null ? Labels.Role(actor.Role).ToLowerInvariant()
         : userId is null ? "automatikus folyamat" : "törölt fiók";

    public static string ActorName(AuditActorInfo? actor, int? userId)
        => actor?.Name ?? (userId is null ? "Rendszer" : $"Felhasználó #{userId}");

    /// <summary>Monogram a végrehajtó jelvényéhez.</summary>
    public static string Initials(AuditActorInfo? actor)
    {
        if (actor is null) return "#";
        var parts = actor.Name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return string.Concat(parts.Take(2).Select(p => char.ToUpperInvariant(p[0])));
    }

    /// <summary>A napló napi csoportjának címe: "Ma", "Tegnap", különben "november 28., szombat" (más évben évszámmal).</summary>
    public static string DayHeading(DateTime localDay, DateTime today)
    {
        var diff = (today.Date - localDay.Date).Days;
        if (diff == 0) return "Ma";
        if (diff == 1) return "Tegnap";
        var text = Labels.DateLong(localDay);
        return localDay.Year == today.Year ? Capitalize(text) : $"{localDay.Year}. {text}";
    }

    private static string Capitalize(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];
}
