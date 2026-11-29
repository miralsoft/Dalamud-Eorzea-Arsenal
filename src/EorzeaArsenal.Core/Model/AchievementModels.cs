using System.Text.Json;
using System.Text.Json.Serialization;

namespace EorzeaArsenal.Model;

/// <summary>
/// One earned achievement of <c>PUT /me/achievements</c> (server 1.5, feature <c>achievements</c>): the game's
/// id, and the UTC day it was earned when the plugin saw it happen. Written as the bare id without a day and
/// as <c>{ "id", "day" }</c> with one, as the contract shows both.
/// </summary>
/// <param name="Id">The game's achievement id (<c>Achievement</c> sheet).</param>
/// <param name="Day">The UTC day it was earned, <c>YYYY-MM-DD</c>; <see langword="null"/> when unknown.</param>
[JsonConverter(typeof(AchievementEntryConverter))]
public sealed record AchievementEntry(int Id, string? Day = null);

/// <summary>Writes an <see cref="AchievementEntry"/> as a number or as <c>{ id, day }</c>, and reads both.</summary>
public sealed class AchievementEntryConverter : JsonConverter<AchievementEntry>
{
    /// <inheritdoc />
    public override AchievementEntry Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.Number)
        {
            return new AchievementEntry(reader.GetInt32());
        }

        if (reader.TokenType != JsonTokenType.StartObject)
        {
            throw new JsonException("An achievement is a number or an object.");
        }

        var id = 0;
        string? day = null;
        while (reader.Read() && reader.TokenType != JsonTokenType.EndObject)
        {
            var name = reader.GetString();
            reader.Read();
            if (string.Equals(name, "id", StringComparison.Ordinal))
            {
                id = reader.TokenType == JsonTokenType.String ? int.Parse(reader.GetString()!, System.Globalization.CultureInfo.InvariantCulture) : reader.GetInt32();
            }
            else if (string.Equals(name, "day", StringComparison.Ordinal))
            {
                day = reader.TokenType == JsonTokenType.Null ? null : reader.GetString();
            }
            else
            {
                reader.Skip();
            }
        }

        return new AchievementEntry(id, day);
    }

    /// <inheritdoc />
    public override void Write(Utf8JsonWriter writer, AchievementEntry value, JsonSerializerOptions options)
    {
        if (value.Day is null)
        {
            writer.WriteNumberValue(value.Id);
            return;
        }

        writer.WriteStartObject();
        writer.WriteNumber("id", value.Id);
        writer.WriteString("day", value.Day);
        writer.WriteEndObject();
    }
}

/// <summary>Body of <c>PUT /me/achievements</c>: what the character has earned, and its job levels.</summary>
public sealed class AchievementsRequest
{
    /// <summary>The character, found by <c>cid_hash</c>; it must exist for the caller (a gear sync creates it).</summary>
    public required CharacterDto Character { get; init; }

    /// <summary>Earned achievements, ascending by id, at most <see cref="AchievementProtocol.MaxPerCall"/>. Only adds.</summary>
    public required IReadOnlyList<AchievementEntry> Achievements { get; init; }

    /// <summary>The level per job abbreviation (<c>PLD</c>, not <c>GLA</c>); left out when none was read.</summary>
    public IReadOnlyDictionary<string, int>? Levels { get; init; }
}

/// <summary>Response of <c>PUT /me/achievements</c>, inside <c>data</c>.</summary>
public sealed class AchievementsResponse
{
    /// <summary>What the server kept.</summary>
    public AchievementsResult? Data { get; init; }
}

/// <summary>What the server kept of one report.</summary>
public sealed class AchievementsResult
{
    /// <summary>The server's id of the character.</summary>
    public string? CharacterId { get; init; }

    /// <summary>How many achievements the server holds for the character now.</summary>
    public int Achievements { get; init; }

    /// <summary>How many of the sent ones were new to the server.</summary>
    public int New { get; init; }

    /// <summary>Ids the server's game data does not know yet (after a patch); sent again later.</summary>
    public int Unknown { get; init; }

    /// <summary>How many job levels were stored.</summary>
    public int Levels { get; init; }

    /// <summary>How many relic stages the achievements ticked.</summary>
    public int RelicStages { get; init; }
}

/// <summary>The limits of the achievement report, as the contract states them.</summary>
public static class AchievementProtocol
{
    /// <summary>The most achievements the server takes in one call.</summary>
    public const int MaxPerCall = 6000;

    /// <summary>Calls per hour per account.</summary>
    public const int MaxCallsPerHour = 60;

    /// <summary>The lowest and highest level the server takes.</summary>
    public const int MinLevel = 1;

    /// <summary>The highest level the server takes.</summary>
    public const int MaxLevel = 200;
}
