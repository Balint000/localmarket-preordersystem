using localmarket_preordersystem.Application.Audit.ListAuditLogs;
using localmarket_preordersystem.Application.Common.Exceptions;
using localmarket_preordersystem.Application.Common.Extensions;
using localmarket_preordersystem.Application.Common.Interfaces;
using localmarket_preordersystem.Application.Common.Models;
using localmarket_preordersystem.Application.Markets.UpdateMarket;
using localmarket_preordersystem.Application.Producers.UpdateMyProducer;
using localmarket_preordersystem.Application.Users.ChangeMyPassword;
using localmarket_preordersystem.Application.Users.RegisterCustomer;
using localmarket_preordersystem.Application.Users.UpdateMyProfile;
using localmarket_preordersystem.Domain.Entity;
using localmarket_preordersystem.Domain.ValueObject;

namespace localmarket_preordersystem.Tests;

/// <summary>Az auditnapló teljessége (mezőszintű változások) és olvashatósága (végrehajtó, név, változáslista).</summary>
public class AuditLogTests
{
    private sealed class PlainHasher : IPasswordHasher
    {
        public string Hash(string password) => "hashed:" + password;
        public bool Verify(string password, string passwordHash) => passwordHash == "hashed:" + password;
    }

    private static User Member(int id, string phone = "+36301234567")
        => User.Register("Anna", "Kiss", $"anna{id}@example.com", "hashed:RegiJelszo1", Role.Producer, phone).WithId(id);

    // ---- mezőszintű különbség ----

    [Fact]
    public void Between_records_only_changed_fields()
    {
        var changes = AuditChanges.Between(
            new { Name = "Alma", Phone = "1", Days = new[] { "Monday" } },
            new { Name = "Alma", Phone = "2", Days = new[] { "Monday", "Saturday" } });

        Assert.Equal(new[] { "Phone", "Days" }, changes.New.Select(p => p.Key).ToArray());
        Assert.Equal("1", changes.Old["Phone"]!.GetValue<string>());
        Assert.False(changes.Old.ContainsKey("Name"));
    }

    [Fact]
    public void Between_without_difference_has_no_changes()
        => Assert.False(AuditChanges.Between(new { A = 1 }, new { A = 1 }).HasChanges);

    // ---- eddig hiányzó naplózások ----

    [Fact]
    public async Task Profile_update_logs_only_the_changed_phone_number()
    {
        var user = Member(5);
        var audit = new FakeAuditLog();
        var handler = new UpdateMyProfileHandler(new FakeUserRepository(user), audit, new FakeCurrentUser(5, Role.Producer), new FakeUnitOfWork());

        await handler.HandleAsync(new UpdateMyProfileCommand("Anna", "Kiss", "+36709999999"));

        var log = Assert.Single(audit.Entries);
        Assert.Equal(("UserProfileUpdated", "User", 5, 5), (log.Action, log.EntityName, log.EntityId, log.UserId));
        var change = Assert.Single(AuditChangeParser.Parse(log.OldValue, log.NewValue));
        Assert.Equal(new AuditChangeDto("PhoneNumber", "+36301234567", "+36709999999", true), change);
    }

    [Fact]
    public async Task Profile_save_without_change_writes_no_log()
    {
        var audit = new FakeAuditLog();
        var handler = new UpdateMyProfileHandler(new FakeUserRepository(Member(5)), audit, new FakeCurrentUser(5, Role.Producer), new FakeUnitOfWork());

        await handler.HandleAsync(new UpdateMyProfileCommand(" Anna ", "Kiss", "+36301234567"));

        Assert.Empty(audit.Entries);
    }

    [Fact]
    public async Task Producer_rename_is_logged_with_old_and_new_name()
    {
        var producer = TestData.ApprovedProducer().WithId(10);
        var audit = new FakeAuditLog();
        var handler = new UpdateMyProducerHandler(new FakeProducerRepository(producer), audit, new FakeUnitOfWork(), new FakeCurrentUser(5, Role.Producer, producerId: 10));

        await handler.HandleAsync(new UpdateMyProducerCommand("Kovács és Fia"));

        var log = Assert.Single(audit.Entries);
        Assert.Equal(("ProducerUpdated", "Producer", 10), (log.Action, log.EntityName, log.EntityId));
        Assert.Equal(new AuditChangeDto("Name", "Kovács Gazdaság", "Kovács és Fia", true), Assert.Single(AuditChangeParser.Parse(log.OldValue, log.NewValue)));
    }

    [Fact]
    public async Task Password_change_is_logged_without_any_secret()
    {
        var audit = new FakeAuditLog();
        var handler = new ChangeMyPasswordHandler(new FakeUserRepository(Member(5)), new PlainHasher(), audit, new FakeCurrentUser(5, Role.Producer), new FakeUnitOfWork());

        await handler.HandleAsync(new ChangeMyPasswordCommand("RegiJelszo1", "UjJelszo123"));

        var log = Assert.Single(audit.Entries);
        Assert.Equal("UserPasswordChanged", log.Action);
        Assert.Null(log.OldValue);
        Assert.Null(log.NewValue);
    }

    [Fact]
    public async Task Registration_log_gets_the_new_user_as_entity_and_actor_after_save()
    {
        var audit = new FakeAuditLog();
        var users = new FakeUserRepository();
        var handler = new RegisterCustomerHandler(users, new PlainHasher(), new FakeUnitOfWork(), audit, new FakeCurrentUser(null, null));

        await handler.HandleAsync(new RegisterCustomerCommand("Elek", "Teszt", "uj@example.com", "Jelszo12345", "+36301234567"));

        var log = Assert.Single(audit.Entries);
        Assert.True(log.IsPending());
        Assert.DoesNotContain("Jelszo12345", log.NewValue);

        // a perzisztencia-réteg a mentés után az adatbázis által kiosztott azonosítót írja be
        (await users.GetByEmailAsync("uj@example.com"))!.WithId(42);
        Assert.True(log.ResolvePending());
        Assert.Equal((42, 42), (log.EntityId, log.UserId!.Value));
    }

    [Fact]
    public async Task Market_update_logs_only_changed_opening_hours()
    {
        var market = Market.Create("Városi piac", "Fő tér 1", [DayOfWeek.Saturday], new TimeOnly(7, 0), new TimeOnly(13, 0)).WithId(3);
        var audit = new FakeAuditLog();
        var handler = new UpdateMarketHandler(new FakeMarketRepository(market), audit, new FakeUnitOfWork(), new FakeCurrentUser(1, Role.Admin));

        await handler.HandleAsync(new UpdateMarketCommand(3, "Városi piac", "Fő tér 1", [DayOfWeek.Saturday], null, null, true, new TimeOnly(7, 0), new TimeOnly(14, 0)));

        var change = Assert.Single(AuditChangeParser.Parse(Assert.Single(audit.Entries).OldValue, audit.Entries[0].NewValue));
        Assert.Equal(("ClosesAt", "13:00:00", "14:00:00"), (change.Field, change.Old, change.New));
    }

    // ---- olvasható lista ----

    [Fact]
    public async Task List_returns_actor_label_and_readable_changes()
    {
        var audit = new FakeAuditLog();
        await audit.RecordAsync(new FakeCurrentUser(1, Role.Admin), "CategoryDeleted", "Category", 7, new { Name = "Pékáru", Description = "" }, null);
        audit.Actors[1] = new AuditActor(1, "Piroska", "Nagy", "admin@example.com", Role.Admin);
        var handler = new ListAuditLogsHandler(audit, new FakeCurrentUser(1, Role.Admin), new FixedTimeProvider(TestData.Now));

        var dto = Assert.Single((await handler.HandleAsync(new ListAuditLogsQuery(null, null))).Items);

        Assert.Equal(new AuditActorDto(1, "Nagy Piroska", "admin@example.com", "Admin"), dto.Actor);
        Assert.Equal("Pékáru", dto.EntityLabel); // a törölt kategória neve a naplózott pillanatképből
        Assert.Contains(dto.Changes!, c => c is { Field: "Name", Old: "Pékáru", New: null });
    }

    [Fact]
    public async Task List_converts_local_days_to_an_utc_range_and_passes_filters()
    {
        var audit = new FakeAuditLog();
        var handler = new ListAuditLogsHandler(audit, new FakeCurrentUser(1, Role.Admin), new FixedTimeProvider(TestData.Now));

        await handler.HandleAsync(new ListAuditLogsQuery("Producer", 10, Action: " ProducerUpdated ", UserId: 5,
            From: new DateOnly(2026, 11, 16), To: new DateOnly(2026, 11, 16)));

        Assert.Equal(new AuditLogFilter("Producer", 10, "ProducerUpdated", 5, false,
            new DateTime(2026, 11, 16, 0, 0, 0, DateTimeKind.Utc), new DateTime(2026, 11, 17, 0, 0, 0, DateTimeKind.Utc)), audit.LastFilter);
    }

    [Fact]
    public async Task List_rejects_reversed_range_and_system_with_user()
    {
        var handler = new ListAuditLogsHandler(new FakeAuditLog(), new FakeCurrentUser(1, Role.Admin), new FixedTimeProvider(TestData.Now));

        await Assert.ThrowsAsync<ValidationException>(() => handler.HandleAsync(new ListAuditLogsQuery(null, null, From: new DateOnly(2026, 11, 20), To: new DateOnly(2026, 11, 1))));
        await Assert.ThrowsAsync<ValidationException>(() => handler.HandleAsync(new ListAuditLogsQuery(null, null, UserId: 3, System: true)));
    }

    [Fact]
    public async Task List_is_admin_only()
    {
        var handler = new ListAuditLogsHandler(new FakeAuditLog(), new FakeCurrentUser(5, Role.Producer, producerId: 10), new FixedTimeProvider(TestData.Now));
        await Assert.ThrowsAsync<ForbiddenAccessException>(() => handler.HandleAsync(new ListAuditLogsQuery(null, null)));
    }

    [Fact]
    public void Parser_flags_unchanged_fields_of_legacy_full_snapshots_and_joins_arrays()
    {
        var changes = AuditChangeParser.Parse(
            """{"Name":"Piac","OpeningDays":["Monday"],"Layout":{"Columns":4}}""",
            """{"Name":"Piac","OpeningDays":["Monday","Saturday"],"Layout":{"Columns":6}}""");

        Assert.Equal(new AuditChangeDto("Name", "Piac", "Piac", false), changes[0]);
        Assert.Equal(new AuditChangeDto("OpeningDays", "Monday", "Monday; Saturday", true), changes[1]);
        Assert.Equal(new AuditChangeDto("Layout.Columns", "4", "6", true), changes[2]);
    }

    [Fact]
    public void Parser_tolerates_invalid_json()
        => Assert.Empty(AuditChangeParser.Parse("{nem json", null));
}
