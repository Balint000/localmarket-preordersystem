using localmarket_preordersystem.Application.Common.Interfaces;
using localmarket_preordersystem.Domain.Entity;
using localmarket_preordersystem.Domain.ValueObject;
using localmarket_preordersystem.Infrastructure.Persistence.Context;
using Microsoft.EntityFrameworkCore;

namespace localmarket_preordersystem.api.Extensions;

/// <summary>
/// Bemutató mintaadatok (csak Development): 2 piac, 20 árus, 38 termék, vevők és rendelések minden állapotban.
/// Additív módban (Seed:Extend=true) a meglévő adatot nem törli, csak a hiányzó elemeket pótolja.
/// </summary>
public static class DemoDataSeeder
{
    private record DemoProducer(int MarketIndex, string Email, string FirstName, string LastName, string StallName, int Stall);
    private record DemoProduct(int ProducerIndex, string Name, string Description, string Category, Allergy[] Allergies, decimal Quantity, Units Unit, decimal Price);
    private enum Scenario { Pending, Accepted, Partial, Ready, PickedUp, NotPickedUp, Disputed, CancelledByCustomer, CancelledBySeller, Rejected }
    private record DemoOrder(int CustomerIndex, int ProducerIndex, int SlotIndex, Scenario Scenario, params (string Product, decimal Qty)[] Lines);

    private static readonly Allergy[] None = [];
    private static readonly Allergy[] Gluten = [Allergy.Gluten];
    private static readonly Allergy[] Milk = [Allergy.Milk];

    private static readonly (string Name, string Description)[] ExtraCategories =
    [
        ("Tojás és baromfi", "Szabad tartású tojás, baromfi"),
        ("Befőtt és savanyúság", "Házi eltevések, savanyúságok"),
        ("Fűszer és tea", "Szárított fűszerek, gyógyteák"),
        ("Gomba", "Friss és szárított gombák"),
        ("Édesség", "Házi sütemények, csokoládé"),
        ("Kézműves termékek", "Szappan, gyertya, kerámia"),
        ("Palánta és virág", "Palánták, vágott- és cserepes virág"),
        ("Hal", "Helyi tavak és halastavak termékei"),
    ];

    private static readonly (string First, string Last, string Email)[] CustomerData =
    [
        ("Teszt", "Vevő", "vevo@localmarket.test"),
        ("Anna", "Varga", "varga.anna@localmarket.test"),
        ("Bence", "Szűcs", "szucs.bence@localmarket.test"),
        ("Zsófia", "Tamás", "tamas.zsofia@localmarket.test"),
    ];

    // Az első 8 árus az 1. piacon (1–8. stand), a következő 12 a 2. piacon (1–12. stand)
    private static readonly DemoProducer[] ProducerData =
    [
        new(0, "kovacs.gazdasag@localmarket.test", "Péter", "Kovács", "Kovács Gazdaság", 1),
        new(0, "szabo.pekseg@localmarket.test", "Anna", "Szabó", "Szabó Pékség", 2),
        new(0, "nagy.sajt@localmarket.test", "Gábor", "Nagy", "Nagy Sajtműhely", 3),
        new(0, "toth.meheszet@localmarket.test", "Katalin", "Tóth", "Tóth Méhészet", 4),
        new(0, "farkas.tanya@localmarket.test", "István", "Farkas", "Farkas Tanya", 5),
        new(0, "horvath.gyumolcsos@localmarket.test", "Éva", "Horváth", "Horváth Gyümölcsös", 6),
        new(0, "balogh.gomba@localmarket.test", "László", "Balogh", "Balogh Gombakert", 7),
        new(0, "lakatos.savanyusag@localmarket.test", "Mária", "Lakatos", "Lakatos Savanyúság", 8),

        new(1, "pal.biokert@localmarket.test", "Dávid", "Pál", "Pál Biokert", 1),
        new(1, "varga.pekmuhely@localmarket.test", "Judit", "Varga", "Varga Pékműhely", 2),
        new(1, "kiss.kecske@localmarket.test", "Tamás", "Kiss", "Kiss Kecskesajt", 3),
        new(1, "fekete.halasto@localmarket.test", "Zoltán", "Fekete", "Fekete Halastó", 4),
        new(1, "simon.szolo@localmarket.test", "Erzsébet", "Simon", "Simon Szőlőbirtok", 5),
        new(1, "molnar.tanya@localmarket.test", "János", "Molnár", "Molnár Tanya", 6),
        new(1, "papp.fuszerkert@localmarket.test", "Ildikó", "Papp", "Papp Fűszerkert", 7),
        new(1, "szucs.edesseg@localmarket.test", "Réka", "Szűcs", "Szűcs Édességműhely", 8),
        new(1, "horvath.kezmuves@localmarket.test", "Nóra", "Horváth", "Horváth Kézműves Műhely", 9),
        new(1, "gal.palanta@localmarket.test", "Sándor", "Gál", "Gál Palántanevelő", 10),
        new(1, "olah.gyumolcs@localmarket.test", "Beáta", "Oláh", "Oláh Gyümölcsös", 11),
        new(1, "racz.zoldseg@localmarket.test", "Ferenc", "Rácz", "Rácz Zöldségeskert", 12),
    ];

    private static readonly DemoProduct[] Products =
    [
        new(0, "Paradicsom", "Szezonális, napon érlelt", "Zöldség", None, 40, Units.Kilogram, 900),
        new(0, "Paprika", "Kaliforniai, vegyes színű", "Zöldség", None, 25, Units.Kilogram, 1100),
        new(0, "Burgonya", "Sárga húsú, főzéshez", "Zöldség", None, 80, Units.Kilogram, 350),
        new(1, "Kovászos kenyér", "1 kg-os, kézzel formázott", "Pékáru", Gluten, 30, Units.Piece, 1400),
        new(1, "Sajtos pogácsa", "10 db-os csomag", "Pékáru", [Allergy.Gluten, Allergy.Milk, Allergy.Eggs], 20, Units.Pack, 1800),
        new(2, "Trappista sajt", "Félkemény, érlelt", "Tejtermék", Milk, 15, Units.Kilogram, 4200),
        new(2, "Natúr joghurt", "500 ml-es üveg", "Tejtermék", Milk, 25, Units.Bottle, 700),
        new(3, "Akácméz", "500 g-os üveg", "Méz és lekvár", None, 40, Units.Bottle, 3200),
        new(3, "Meggylekvár", "Házi, 300 g", "Méz és lekvár", None, 30, Units.Bottle, 1500),
        new(4, "Szabad tartású tojás", "10 db-os doboz", "Tojás és baromfi", [Allergy.Eggs], 40, Units.Pack, 1800),
        new(4, "Házi kolbász", "Füstölt, vékony", "Hús és felvágott", None, 15, Units.Kilogram, 4800),
        new(5, "Alma", "Házi, vegyszermentes", "Gyümölcs", None, 60, Units.Kilogram, 450),
        new(5, "Körte", "Vilmoskörte", "Gyümölcs", None, 40, Units.Kilogram, 600),
        new(6, "Csiperkegomba", "Frissen szedett", "Gomba", None, 15, Units.Kilogram, 1800),
        new(7, "Csemegeuborka", "Ecetes, 720 ml", "Befőtt és savanyúság", None, 35, Units.Bottle, 1300),
        new(7, "Savanyú káposzta", "Házi erjesztésű", "Befőtt és savanyúság", None, 20, Units.Kilogram, 900),

        new(8, "Sárgarépa", "Hosszú, édes", "Zöldség", None, 35, Units.Kilogram, 450),
        new(8, "Cukkini", "Bio, friss", "Zöldség", None, 30, Units.Kilogram, 800),
        new(9, "Teljes kiőrlésű kenyér", "0,5 kg-os", "Pékáru", Gluten, 25, Units.Piece, 1100),
        new(9, "Vajas kifli", "6 db-os csomag", "Pékáru", [Allergy.Gluten, Allergy.Milk], 25, Units.Pack, 1500),
        new(10, "Kecskesajt", "Friss, natúr", "Tejtermék", Milk, 12, Units.Kilogram, 5200),
        new(10, "Kefir", "1 l-es üveg", "Tejtermék", Milk, 20, Units.Bottle, 900),
        new(11, "Pisztráng", "Frissen fogott, egész", "Hal", None, 12, Units.Kilogram, 3800),
        new(12, "Almalé", "100%-os, 1 l-es üveg", "Italok", None, 30, Units.Bottle, 900),
        new(12, "Bodzaszörp", "Házi, 0,5 l-es üveg", "Italok", None, 30, Units.Bottle, 1100),
        new(13, "Egész csirke", "Szabad tartású, ~1,8 kg", "Tojás és baromfi", None, 12, Units.Piece, 4500),
        new(13, "Füstölt sonka", "Szeletelve", "Hús és felvágott", None, 10, Units.Kilogram, 5200),
        new(14, "Szárított oregánó", "20 g-os zacskó", "Fűszer és tea", None, 50, Units.Pack, 800),
        new(14, "Gyógytea keverék", "Menta-citromfű, 50 g", "Fűszer és tea", None, 40, Units.Pack, 1200),
        new(15, "Mézes puszedli", "20 db-os csomag", "Édesség", [Allergy.Gluten, Allergy.Eggs], 18, Units.Pack, 2000),
        new(15, "Almás pite", "Egész tepsi, házi", "Édesség", [Allergy.Gluten, Allergy.Eggs, Allergy.Milk], 10, Units.Piece, 3200),
        new(16, "Levendulás szappan", "Natúr, kézzel készült", "Kézműves termékek", None, 40, Units.Piece, 1400),
        new(16, "Méhviasz gyertya", "Kézzel öntött", "Kézműves termékek", None, 30, Units.Piece, 2200),
        new(17, "Paradicsompalánta", "10 db-os tálca", "Palánta és virág", None, 25, Units.Pack, 1600),
        new(17, "Fűszernövény cserép", "Bazsalikom", "Palánta és virág", None, 25, Units.Piece, 1200),
        new(18, "Szilvalekvár", "Házi, 300 g", "Méz és lekvár", None, 30, Units.Bottle, 1400),
        new(18, "Őszibarack", "Érett, édes", "Gyümölcs", None, 35, Units.Kilogram, 900),
        new(19, "Saláta", "Fejes, friss", "Zöldség", None, 40, Units.Piece, 400),
        new(19, "Kelkáposzta", "Tavaszi", "Zöldség", None, 30, Units.Kilogram, 600),
    ];

    // Rendelések: minden állapotból legalább egy, a riportokhoz és a vitás nézethez
    private static readonly DemoOrder[] Orders =
    [
        new(0, 0, 0, Scenario.Pending, ("Paradicsom", 2), ("Paprika", 1)),
        new(0, 1, 0, Scenario.Accepted, ("Kovászos kenyér", 1), ("Sajtos pogácsa", 1)),
        new(1, 2, 0, Scenario.Partial, ("Trappista sajt", 2), ("Natúr joghurt", 3)),
        new(1, 3, 1, Scenario.Ready, ("Akácméz", 1), ("Meggylekvár", 2)),
        new(2, 4, 0, Scenario.PickedUp, ("Szabad tartású tojás", 2), ("Házi kolbász", 1)),
        new(2, 5, 0, Scenario.PickedUp, ("Alma", 3), ("Körte", 2)),
        new(3, 6, 0, Scenario.NotPickedUp, ("Csiperkegomba", 1)),
        new(3, 7, 0, Scenario.Disputed, ("Csemegeuborka", 2), ("Savanyú káposzta", 1)),
        new(1, 0, 1, Scenario.PickedUp, ("Burgonya", 5)),
        new(2, 1, 1, Scenario.CancelledByCustomer, ("Kovászos kenyér", 2)),
        new(3, 2, 1, Scenario.CancelledBySeller, ("Trappista sajt", 1)),
        new(0, 4, 1, Scenario.Rejected, ("Házi kolbász", 2)),

        new(0, 8, 0, Scenario.Pending, ("Sárgarépa", 2), ("Cukkini", 2)),
        new(0, 9, 0, Scenario.Accepted, ("Teljes kiőrlésű kenyér", 1), ("Vajas kifli", 2)),
        new(1, 10, 0, Scenario.PickedUp, ("Kecskesajt", 1), ("Kefir", 2)),
        new(1, 11, 0, Scenario.Ready, ("Pisztráng", 2)),
        new(2, 12, 0, Scenario.Partial, ("Almalé", 4), ("Bodzaszörp", 2)),
        new(2, 13, 0, Scenario.PickedUp, ("Egész csirke", 1), ("Füstölt sonka", 1)),
        new(3, 15, 0, Scenario.NotPickedUp, ("Almás pite", 1)),
        new(3, 16, 0, Scenario.Disputed, ("Levendulás szappan", 2), ("Méhviasz gyertya", 1)),
        new(1, 14, 0, Scenario.PickedUp, ("Szárított oregánó", 3), ("Gyógytea keverék", 2)),
        new(2, 18, 1, Scenario.CancelledByCustomer, ("Szilvalekvár", 2)),
        new(3, 19, 1, Scenario.CancelledBySeller, ("Saláta", 3)),
        new(0, 17, 1, Scenario.Rejected, ("Paradicsompalánta", 2)),
    ];

    public static async Task SeedAsync(MarketDbContext db, IPasswordHasher hasher, string password, bool additive = false)
    {
        // Alapesetben csak üres adatbázisnál fut; additív módban a hiányzó elemeket pótolja
        if (!additive && await db.Producers.AnyAsync()) return;

        var passwordHash = hasher.Hash(password);
        var now = DateTime.Now;

        // Piacok: a második csak akkor jön létre, ha még nincs
        var market1 = await db.Markets.OrderBy(m => m.Id).FirstAsync();
        var market2 = await db.Markets.FirstOrDefaultAsync(m => m.Name == "Győri Termelői Piac");
        if (market2 is null)
        {
            market2 = Market.Create("Győri Termelői Piac", "Széchenyi tér 9.", [DayOfWeek.Wednesday],
                new TimeOnly(7, 0), new TimeOnly(13, 0));
            market2.UpdateLocation(47.6875, 17.6504);
            market2.SetLayout(MarketLayout.Create(14, 8,
                Enumerable.Range(0, 6).Select(i => new MarketStall(i + 1, 1 + i * 2, 1, 2, 2))
                    .Concat(Enumerable.Range(0, 6).Select(i => new MarketStall(i + 7, 1 + i * 2, 5, 2, 2)))));
            db.Markets.Add(market2);
        }

        // Hiányzó kategóriák
        var existingCategories = await db.Categories.Select(c => c.Name).ToListAsync();
        foreach (var (name, description) in ExtraCategories.Where(c => !existingCategories.Contains(c.Name)))
            db.Categories.Add(Category.Create(name, description));
        await db.SaveChangesAsync();

        var categories = await db.Categories.ToDictionaryAsync(c => c.Name);
        var markets = new[] { market1, market2 };
        var marketDays = markets.Select(m => NextOpeningDay(m, DateTime.Today)).ToArray();
        var users = await db.Users.ToDictionaryAsync(u => u.Email);

        // Vevők: a meglévő megmarad, a hiányzó létrejön
        var customers = new List<User>();
        foreach (var (first, last, email) in CustomerData)
        {
            if (!users.TryGetValue(email, out var c))
            {
                c = User.Register(first, last, email, passwordHash, Role.Customer, "+36201234567");
                db.Users.Add(c);
                users[email] = c;
            }
            customers.Add(c);
        }

        // Árusok: név alapján párosít; a már foglalt standot nem veszi el (0 = nincs kiosztva)
        var existingProducers = await db.Producers.ToListAsync();
        var takenStalls = existingProducers
            .Where(p => p.StallNumber > 0)
            .Select(p => (p.MarketId, p.StallNumber))
            .ToHashSet();

        var producers = new List<Producer>();
        foreach (var d in ProducerData)
        {
            var market = markets[d.MarketIndex];
            var producer = existingProducers.FirstOrDefault(p => p.Name == d.StallName && p.MarketId == market.Id);
            if (producer is null)
            {
                var stall = takenStalls.Contains((market.Id, d.Stall)) ? 0 : d.Stall;
                if (stall > 0) takenStalls.Add((market.Id, stall));

                if (!users.TryGetValue(d.Email, out var user))
                {
                    user = User.Register(d.FirstName, d.LastName, d.Email, passwordHash, Role.Producer, "+36301234567");
                    db.Users.Add(user);
                    users[d.Email] = user;
                }
                producer = Producer.Register(market, d.StallName, stall);
                producer.Approve();
                user.AttachProducerProfile(producer);
            }
            producers.Add(producer);
        }
        await db.SaveChangesAsync();

        // Termékek és heti készlet: csak ami hiányzik
        var existingProducts = await db.Products.Include(p => p.WeeklyStocks).ToListAsync();
        var productsByName = new Dictionary<string, Product>();
        foreach (var p in Products)
        {
            var producer = producers[p.ProducerIndex];
            var day = marketDays[ProducerData[p.ProducerIndex].MarketIndex];

            var product = existingProducts.FirstOrDefault(x => x.ProducerId == producer.Id && x.Name == p.Name);
            if (product is null)
            {
                product = Product.Create(producer, p.Name, p.Description, [categories[p.Category]], p.Allergies);
                db.Products.Add(product);
            }
            if (product.GetStockForWeek(day) is null)
                product.AddWeeklyStock(day, p.Quantity, p.Unit, p.Price);

            productsByName[p.Name] = product;
        }
        await db.SaveChangesAsync();

        // Átvételi idősávok: csak ha az árusnak még nincs a piacnapra
        var slotsByProducer = new Dictionary<int, PickupSlot[]>();
        for (var i = 0; i < producers.Count; i++)
        {
            var producer = producers[i];
            var day = marketDays[ProducerData[i].MarketIndex];
            var daySlots = await db.PickupSlots
                .Where(s => s.ProducerId == producer.Id && s.Date.Date == day.Date)
                .OrderBy(s => s.StartTime)
                .ToListAsync();
            if (daySlots.Count == 0)
            {
                daySlots =
                [
                    PickupSlot.Create(producer, day, new TimeOnly(8, 0), new TimeOnly(10, 0), 10),
                    PickupSlot.Create(producer, day, new TimeOnly(10, 0), new TimeOnly(12, 0), 10),
                ];
                db.PickupSlots.AddRange(daySlots);
            }
            slotsByProducer[i] = daySlots.ToArray();
        }
        await db.SaveChangesAsync();

        // Rendelések: csak ha a vevőnek még nincs rendelése az adott árusnál
        foreach (var o in Orders)
        {
            var producer = producers[o.ProducerIndex];
            var customer = customers[o.CustomerIndex];
            if (await db.Orders.AnyAsync(x => x.ProducerId == producer.Id && x.UserId == customer.Id)) continue;

            var slotArray = slotsByProducer[o.ProducerIndex];
            var slot = slotArray[Math.Min(o.SlotIndex, slotArray.Length - 1)];
            var lines = o.Lines.Select(l => (Product: productsByName[l.Product], Quantity: l.Qty)).ToList();

            var order = Order.Place(customer, slot, lines, now);
            order.SetPayment(PaymentMethod.Cash);

            var pickupDay = slot.Date.Date;
            var duringPickup = pickupDay.AddHours(9);
            var afterPickup = pickupDay.AddHours(13);

            void ReleaseAll() { foreach (var (p, q) in lines) p.ReleaseStockForPickup(slot.Date, q); }

            switch (o.Scenario)
            {
                case Scenario.Pending:
                    break;
                case Scenario.Accepted:
                    order.Accept(now);
                    break;
                case Scenario.Partial:
                {
                    // az első tételből 1 egységgel kevesebbet vállal az árus
                    var fulfilled = lines.ToDictionary(l => l.Product.Id, l => l.Quantity);
                    fulfilled[lines[0].Product.Id] = lines[0].Quantity - 1;
                    order.AcceptPartially(fulfilled, now);
                    lines[0].Product.ReleaseStockForPickup(slot.Date, 1);
                    break;
                }
                case Scenario.Ready:
                    order.Accept(now);
                    order.MarkReady(now);
                    break;
                case Scenario.PickedUp:
                    order.Accept(now);
                    order.MarkReady(now);
                    order.MarkPickedUp(duringPickup);
                    break;
                case Scenario.NotPickedUp:
                    order.Accept(now);
                    order.MarkReady(now);
                    order.MarkNotPickedUp(afterPickup);
                    break;
                case Scenario.Disputed:
                    order.Accept(now);
                    order.MarkReady(now);
                    order.MarkPickedUp(duringPickup);
                    order.Dispute("Nem a rendelt mennyiséget kaptam meg.", afterPickup);
                    break;
                case Scenario.CancelledByCustomer:
                    order.CancelByCustomer(now, TimeSpan.FromHours(12));
                    ReleaseAll();
                    break;
                case Scenario.CancelledBySeller:
                    order.Accept(now);
                    order.CancelBySeller(now, "Elfagyott a termés.");
                    ReleaseAll();
                    break;
                case Scenario.Rejected:
                    order.Reject("A termék elfogyott.");
                    ReleaseAll();
                    break;
            }

            db.Orders.Add(order);
        }

        await db.SaveChangesAsync();
    }

    private static DateTime NextOpeningDay(Market market, DateTime today)
    {
        for (var i = 1; i <= 7; i++)
        {
            var day = today.Date.AddDays(i);
            if (market.OpeningDays.Contains(day.DayOfWeek)) return day;
        }
        return today.Date.AddDays(1);
    }
}
