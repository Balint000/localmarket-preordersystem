using System.Globalization;
using System.Text.Json;
using localmarket_preordersystem.Application.Common.Models;
using localmarket_preordersystem.Domain.Entity;

namespace localmarket_preordersystem.Application.Audit.ListAuditLogs;

/// <summary>A bejegyzést végző felhasználó (név, e-mail, szerepkör) — a kliensnek nem kell külön feloldania az azonosítót.</summary>
public sealed record AuditActorDto(int Id, string Name, string Email, string Role);

/// <summary>
/// Egy mező a naplóbejegyzésben: <see cref="Old"/> → <see cref="New"/>. Létrehozásnál csak új, törlésnél csak régi érték van.
/// <see cref="Changed"/> hamis, ha a mező mindkét oldalon azonos (régi, teljes pillanatképes bejegyzéseknél); a felület elrejtheti.
/// </summary>
public sealed record AuditChangeDto(string Field, string? Old, string? New, bool Changed);

/// <param name="Actor">Null, ha rendszerfolyamat végezte, vagy a felhasználó azóta törlődött.</param>
/// <param name="EntityLabel">Az érintett entitás olvasható neve (pl. termék- vagy árusnév); törölt entitásnál a naplózott névből.</param>
/// <param name="Changes">Mezőnkénti, olvasható változáslista (régi → új); az OldValue/NewValue a nyers JSON.</param>
public sealed record AuditLogDto(
    int Id, int? UserId, string Action, string EntityName, int EntityId,
    string? OldValue, string? NewValue, DateTime CreatedAt,
    AuditActorDto? Actor = null,
    string? EntityLabel = null,
    IReadOnlyList<AuditChangeDto>? Changes = null)
{
    public static AuditLogDto From(Logs l) => From(new AuditLogEntry(l, null, null));

    public static AuditLogDto From(AuditLogEntry entry)
    {
        var l = entry.Log;
        var actor = entry.Actor is { } a
            ? new AuditActorDto(a.Id, $"{a.LastName} {a.FirstName}".Trim(), a.Email, a.Role.ToString())
            : null;
        var changes = AuditChangeParser.Parse(l.OldValue, l.NewValue);
        var label = entry.EntityLabel ?? AuditChangeParser.NameFrom(l.OldValue) ?? AuditChangeParser.NameFrom(l.NewValue);
        return new AuditLogDto(l.Id, l.UserId, l.Action, l.EntityName, l.EntityId, l.OldValue, l.NewValue, l.CreatedAt, actor, label, changes);
    }
}

/// <summary>
/// A naplózott JSON pillanatképekből olvasható mezőlista. Beágyazott objektumoknál pontozott mezőnevet ad
/// (pl. "Layout.Columns"), egyszerű tömböket pontosvesszővel fűz össze. Hibás JSON esetén üres listát ad — a nyers érték
/// ilyenkor is elérhető marad.
/// </summary>
public static class AuditChangeParser
{
    private const int MaxDepth = 3;

    /// <summary>Tömbelemek elválasztója. Nem vessző, mert a magyar tizedesjel is az ("1,5 kg").</summary>
    public const string ListSeparator = "; ";

    public static IReadOnlyList<AuditChangeDto> Parse(string? oldJson, string? newJson)
    {
        var oldFields = Flatten(oldJson);
        var newFields = Flatten(newJson);
        var result = new List<AuditChangeDto>();

        var keys = oldFields.Keys.Concat(newFields.Keys).Distinct();
        foreach (var key in keys)
        {
            var hasOld = oldFields.TryGetValue(key, out var o);
            var hasNew = newFields.TryGetValue(key, out var n);
            // csak a mindkét oldalon azonos értékű mező "változatlan" (régi, teljes pillanatképes bejegyzéseknél fordul elő)
            var changed = !(hasOld && hasNew && string.Equals(o, n, StringComparison.Ordinal));
            result.Add(new AuditChangeDto(key, hasOld ? o : null, hasNew ? n : null, changed));
        }
        return result;
    }

    /// <summary>A pillanatkép "Name" mezője (törölt entitás nevének megőrzéséhez).</summary>
    public static string? NameFrom(string? json)
    {
        var fields = Flatten(json);
        return fields.TryGetValue("Name", out var name) && !string.IsNullOrWhiteSpace(name) ? name : null;
    }

    private static Dictionary<string, string?> Flatten(string? json)
    {
        var result = new Dictionary<string, string?>(StringComparer.Ordinal);
        if (string.IsNullOrWhiteSpace(json)) return result;
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind == JsonValueKind.Object)
                Walk(doc.RootElement, "", 0, result);
            else
                result["Value"] = Format(doc.RootElement);
        }
        catch (JsonException)
        {
            // hibás/régi formátum: a nyers JSON-t a DTO továbbra is tartalmazza
        }
        return result;
    }

    private static void Walk(JsonElement obj, string prefix, int depth, Dictionary<string, string?> into)
    {
        foreach (var p in obj.EnumerateObject())
        {
            var key = prefix + p.Name;
            if (p.Value.ValueKind == JsonValueKind.Object && depth < MaxDepth)
                Walk(p.Value, key + ".", depth + 1, into);
            else
                into[key] = Format(p.Value);
        }
    }

    private static string? Format(JsonElement e) => e.ValueKind switch
    {
        JsonValueKind.Null or JsonValueKind.Undefined => null,
        JsonValueKind.String => e.GetString(),
        JsonValueKind.Number => e.TryGetDecimal(out var d) ? d.ToString(CultureInfo.InvariantCulture) : e.GetRawText(),
        JsonValueKind.True => "true",
        JsonValueKind.False => "false",
        JsonValueKind.Array when e.EnumerateArray().All(x => x.ValueKind is JsonValueKind.String or JsonValueKind.Number or JsonValueKind.True or JsonValueKind.False)
            => string.Join(ListSeparator, e.EnumerateArray().Select(Format)),
        _ => e.GetRawText()
    };
}
