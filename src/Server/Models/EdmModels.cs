using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace HMA.ContractsServer.Models;

public sealed class IntegerToStringConverter : JsonConverter<int>
{
    public override int Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.String && int.TryParse(reader.GetString(), out var parsed))
        {
            return parsed;
        }
        return reader.TokenType == JsonTokenType.Number ? reader.GetInt32() : 0;
    }

    public override void Write(Utf8JsonWriter writer, int value, JsonSerializerOptions options)
        => writer.WriteStringValue(value.ToString(CultureInfo.InvariantCulture));
}

public sealed class Int64ToStringConverter : JsonConverter<long>
{
    public override long Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.String && long.TryParse(reader.GetString(), out var parsed))
        {
            return parsed;
        }
        return reader.TokenType == JsonTokenType.Number ? reader.GetInt64() : 0L;
    }

    public override void Write(Utf8JsonWriter writer, long value, JsonSerializerOptions options)
        => writer.WriteStringValue(value.ToString(CultureInfo.InvariantCulture));
}

public sealed class BooleanToStringConverter : JsonConverter<bool>
{
    public override bool Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.String && bool.TryParse(reader.GetString(), out var parsed))
        {
            return parsed;
        }
        return reader.TokenType == JsonTokenType.True;
    }

    public override void Write(Utf8JsonWriter writer, bool value, JsonSerializerOptions options)
        => writer.WriteStringValue(value ? "true" : "false");
}

public sealed class FloatToStringConverter : JsonConverter<float>
{
    public override float Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.String &&
            float.TryParse(reader.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed))
        {
            return parsed;
        }
        return reader.TokenType == JsonTokenType.Number ? reader.GetSingle() : 0f;
    }

    public override void Write(Utf8JsonWriter writer, float value, JsonSerializerOptions options)
        => writer.WriteStringValue(value.ToString(CultureInfo.InvariantCulture));
}

public sealed class AnyToJsonStringConverter<T> : JsonConverter<T>
{
    private static readonly JsonSerializerOptions InnerOptions = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    public override T? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        var raw = reader.GetString();
        return string.IsNullOrEmpty(raw) ? default : JsonSerializer.Deserialize<T>(raw, InnerOptions);
    }

    public override void Write(Utf8JsonWriter writer, T value, JsonSerializerOptions options)
        => writer.WriteStringValue(JsonSerializer.Serialize(value, InnerOptions));
}

public static class OSuiteQueryHelper
{
    public static string Unquote(string? raw)
    {
        if (string.IsNullOrEmpty(raw))
        {
            return string.Empty;
        }
        return raw.Length >= 2 && raw[0] == '\'' && raw[^1] == '\''
            ? raw[1..^1]
            : raw;
    }
}

public sealed class NormalizedStringBinder : IModelBinder
{
    public Task BindModelAsync(ModelBindingContext bindingContext)
    {
        var raw = bindingContext.ValueProvider.GetValue(bindingContext.ModelName).FirstValue;
        bindingContext.Result = ModelBindingResult.Success(OSuiteQueryHelper.Unquote(raw));
        return Task.CompletedTask;
    }
}

public sealed class SplitNormalizedStringBinder : IModelBinder
{
    private static readonly char[] Separators = [',', ';'];

    public Task BindModelAsync(ModelBindingContext bindingContext)
    {
        var raw = OSuiteQueryHelper.Unquote(
            bindingContext.ValueProvider.GetValue(bindingContext.ModelName).FirstValue);
        var list = string.IsNullOrWhiteSpace(raw)
            ? new List<string>()
            : raw.Split(Separators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
        bindingContext.Result = ModelBindingResult.Success(list);
        return Task.CompletedTask;
    }
}

public sealed class NormalizedJsonBinder : IModelBinder
{
    private static readonly JsonSerializerOptions ReadOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public Task BindModelAsync(ModelBindingContext bindingContext)
    {
        var raw = OSuiteQueryHelper.Unquote(
            bindingContext.ValueProvider.GetValue(bindingContext.ModelName).FirstValue);
        if (string.IsNullOrWhiteSpace(raw))
        {
            bindingContext.Result = ModelBindingResult.Success(null);
            return Task.CompletedTask;
        }

        try
        {
            var parsed = JsonSerializer.Deserialize(raw, bindingContext.ModelType, ReadOptions);
            bindingContext.Result = ModelBindingResult.Success(parsed);
        }
        catch (JsonException)
        {
            bindingContext.Result = ModelBindingResult.Success(null);
        }
        return Task.CompletedTask;
    }
}

[AttributeUsage(AttributeTargets.Property)]
public sealed class NormalizedStringAttribute : ModelBinderAttribute
{
    public NormalizedStringAttribute(string? name = null) : base(typeof(NormalizedStringBinder))
    {
        Name = name;
    }
}

[AttributeUsage(AttributeTargets.Property)]
public sealed class SplitNormalizedStringAttribute : ModelBinderAttribute
{
    public SplitNormalizedStringAttribute(string? name = null) : base(typeof(SplitNormalizedStringBinder))
    {
        Name = name;
    }
}

[AttributeUsage(AttributeTargets.Property)]
public sealed class NormalizedJsonAttribute : ModelBinderAttribute
{
    public NormalizedJsonAttribute(string? name = null) : base(typeof(NormalizedJsonBinder))
    {
        Name = name;
    }
}

public sealed class ODataEnvelope<T>
{
    [JsonPropertyName("d")]
    public required T Data { get; init; }
}

public sealed class ODataEntry<T>
{
    [JsonPropertyName("results")]
    public T? Results { get; init; }
}

public sealed class ODataFeed<T>
{
    [JsonPropertyName("results")]
    public required List<T> Results { get; init; }

    [JsonPropertyName("__count")]
    public int Count { get; init; }
}

public sealed class ODataKeyValue<T>
{
    public required T Key { get; init; }
}

public sealed class OSStatusDto
{
    public required string ClientIP { get; init; }
}

public sealed class TargetDto
{
    public string Name { get; set; } = string.Empty;
    public int WeaponToken { get; set; }
    public int OutfitToken { get; set; }
    public int AmmoType { get; set; }
    public int SpecialSituation { get; set; }
}

public sealed class TargetsWrapper
{
    public List<TargetDto> Targets { get; set; } = [];
}

public sealed class RestrictionsWrapper
{
    public List<int> Restrictions { get; set; } = [];
}

public sealed class CompetitionDto
{
    [JsonConverter(typeof(IntegerToStringConverter))]
    [JsonPropertyName("_id")]
    public int Id { get; set; }
    public DateTime EndTimeUTC { get; set; }
    public bool AllowInvites { get; set; }
    public string CompetitionCreator { get; set; } = string.Empty;
    public int DaysRemaining { get; set; }
}

public sealed class CompetitionWrapper
{
    public List<CompetitionDto> Competition { get; set; } = [];
}

public sealed class ContractDto
{
    [JsonPropertyName("_id")]
    public string Id { get; set; } = string.Empty;
    public string DisplayId { get; set; } = string.Empty;
    public int LevelIndex { get; set; }
    public int CheckpointIndex { get; set; }
    public int Difficulty { get; set; }
    public int ExitId { get; set; }
    public string UserId { get; set; } = string.Empty;
    public string UserName { get; set; } = string.Empty;
    public int Likes { get; set; }
    public int Dislikes { get; set; }
    public int Plays { get; set; }
    public int UserScore { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string? CompetitionLeader { get; set; }
    public int CompetitionHighestScore { get; set; }
    public string HighestScoringFriendName { get; set; } = string.Empty;
    public int HighestScoringFriendScore { get; set; }
    public int StartingWeaponToken { get; set; }
    public int StartingOutfitToken { get; set; }

    [JsonConverter(typeof(AnyToJsonStringConverter<TargetsWrapper>))]
    public TargetsWrapper Targets { get; set; } = new();

    [JsonConverter(typeof(AnyToJsonStringConverter<RestrictionsWrapper>))]
    public RestrictionsWrapper Restrictions { get; set; } = new();

    [JsonConverter(typeof(AnyToJsonStringConverter<CompetitionWrapper>))]
    public CompetitionWrapper? Competition { get; set; }
}

public sealed class GetUserOverviewDataDto
{
    public int WalletAmount { get; set; }
    public int ContractPlays { get; set; }
    public int RichestRank { get; set; }
    public int RichestAverage { get; set; }
    public int TrophiesEarned { get; set; }
    public int CompetitionPlays { get; set; }
    public int DeadliestRank { get; set; }
    public int DeadliestAverage { get; set; }
    public int ContractsCreated { get; set; }
    public int ContractsCreatedLikes { get; set; }
    public int PopularRank { get; set; }
    public int PopularAverage { get; set; }
}

public sealed class ScoreComparisonDto
{
    public string FriendName { get; set; } = string.Empty;
    public int FriendScore { get; set; }
    public int CountryAverage { get; set; }
    public int WorldAverage { get; set; }
}

public sealed class ScoreEntryDto
{
    public int Rank { get; set; }
    public string UserId { get; set; } = string.Empty;
    public int Score { get; set; }
    public int Rating { get; set; }
}

public sealed class UserTokenDataDto
{
    public int TokenId { get; set; }
    public int SubId { get; set; }
    public int Level { get; set; }
}

public sealed class MessageDto
{
    [JsonPropertyName("_id")]
    [JsonConverter(typeof(IntegerToStringConverter))]
    public int Id { get; set; }
    public string FromId { get; set; } = string.Empty;
    public int Category { get; set; }
    public long TimestampUTC { get; set; }
    public bool IsRead { get; set; }
    public int TextTemplateId { get; set; }
    public string TemplateData { get; set; } = string.Empty;
}
