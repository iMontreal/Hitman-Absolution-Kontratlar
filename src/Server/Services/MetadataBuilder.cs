using System.Text.Json.Serialization;

namespace HMA.ContractsServer.Services;

public sealed class EdmClientConfiguration
{
    public int MetricsThreshold { get; set; }
    public int MetricsPriorityThreshold { get; set; }
    public bool UsageTrackingEnabled { get; set; }
    public int UsageTrackingSamplingInterval { get; set; }
    public int UsageTrackingMetricsInterval { get; set; }
}

public sealed class EdmProperty
{
    public required string Name { get; init; }
    public required string Type { get; init; }
    public bool Nullable { get; init; }
}

public sealed class EdmEntityType
{
    public required string Name { get; init; }
    public required List<EdmProperty> Properties { get; init; }
}

public sealed class SFunctionParameter
{
    public required string Name { get; init; }
    public required string Type { get; init; }
}

public sealed class EdmFunctionImport
{
    public required string Name { get; init; }
    public required string HttpMethod { get; init; }
    public string? ReturnType { get; init; }
    public List<SFunctionParameter>? Parameters { get; init; }
}

public sealed class EdmEntityContainer
{
    public required List<EdmFunctionImport> FunctionImports { get; init; }
}

public sealed class EdmSchema
{
    public required string Namespace { get; init; }
    public required List<EdmEntityType> EntityTypes { get; init; }
    public required List<EdmEntityContainer> EntityContainers { get; init; }
}

public sealed class OSMetadata
{
    public required EdmClientConfiguration ClientConfiguration { get; init; }
    public required List<EdmSchema> Schemas { get; init; }
}

/// Generates the exact OSuite EDM JSON schema expected by HMA.exe on startup.
public static class MetadataBuilder
{
    private const string SchemaNs = "HM5";

    public static OSMetadata Build()
    {
        return new OSMetadata
        {
            ClientConfiguration = new EdmClientConfiguration
            {
                UsageTrackingEnabled = false
            },
            Schemas =
            [
                new EdmSchema
                {
                    Namespace = SchemaNs,
                    EntityTypes = BuildEntityTypes(),
                    EntityContainers =
                    [
                        new EdmEntityContainer
                        {
                            FunctionImports = BuildFunctionImports()
                        }
                    ]
                }
            ]
        };
    }

    private static EdmProperty Prop(string name, string type, bool nullable = false)
        => new() { Name = name, Type = type, Nullable = nullable };

    private static SFunctionParameter Param(string name, string type)
        => new() { Name = name, Type = type };

    private static EdmFunctionImport Func(string name, string method, string? returnType, params SFunctionParameter[] parameters)
        => new()
        {
            Name = name,
            HttpMethod = method,
            ReturnType = returnType,
            Parameters = parameters.Length == 0 ? null : parameters.ToList()
        };

    private static List<EdmEntityType> BuildEntityTypes() =>
    [
        new EdmEntityType
        {
            Name = "Contract",
            Properties =
            [
                Prop("_id", "Edm.String"),
                Prop("DisplayId", "Edm.String"),
                Prop("LevelIndex", "Edm.Int32"),
                Prop("CheckpointIndex", "Edm.Int32"),
                Prop("Difficulty", "Edm.Int32"),
                Prop("ExitId", "Edm.Int32"),
                Prop("UserId", "Edm.String"),
                Prop("UserName", "Edm.String"),
                Prop("Likes", "Edm.Int32"),
                Prop("Dislikes", "Edm.Int32"),
                Prop("Plays", "Edm.Int32"),
                Prop("UserScore", "Edm.Int32"),
                Prop("Title", "Edm.String"),
                Prop("Description", "Edm.String"),
                Prop("CompetitionLeader", "Edm.String"),
                Prop("CompetitionHighestScore", "Edm.Int32"),
                Prop("HighestScoringFriendName", "Edm.String"),
                Prop("HighestScoringFriendScore", "Edm.Int32"),
                Prop("StartingWeaponToken", "Edm.Int32"),
                Prop("StartingOutfitToken", "Edm.Int32"),
                Prop("Targets", "Edm.String"),
                Prop("Restrictions", "Edm.String"),
                Prop("Competition", "Edm.String")
            ]
        },
        new EdmEntityType
        {
            Name = "GetUserOverviewData",
            Properties =
            [
                Prop("WalletAmount", "Edm.Int32"),
                Prop("ContractPlays", "Edm.Int32"),
                Prop("RichestRank", "Edm.Int32"),
                Prop("RichestAverage", "Edm.Int32"),
                Prop("TrophiesEarned", "Edm.Int32"),
                Prop("CompetitionPlays", "Edm.Int32"),
                Prop("DeadliestRank", "Edm.Int32"),
                Prop("DeadliestAverage", "Edm.Int32"),
                Prop("ContractsCreated", "Edm.Int32"),
                Prop("ContractsCreatedLikes", "Edm.Int32"),
                Prop("PopularRank", "Edm.Int32"),
                Prop("PopularAverage", "Edm.Int32")
            ]
        },
        new EdmEntityType
        {
            Name = "Message",
            Properties =
            [
                Prop("_id", "Edm.String"),
                Prop("FromId", "Edm.String"),
                Prop("Category", "Edm.Int32"),
                Prop("TimestampUTC", "Edm.Int64"),
                Prop("IsRead", "Edm.Boolean"),
                Prop("TextTemplateId", "Edm.Int32"),
                Prop("TemplateData", "Edm.String")
            ]
        },
        new EdmEntityType
        {
            Name = "ScoreComparison",
            Properties =
            [
                Prop("FriendName", "Edm.String"),
                Prop("FriendScore", "Edm.Int32"),
                Prop("CountryAverage", "Edm.Int32"),
                Prop("WorldAverage", "Edm.Int32")
            ]
        },
        new EdmEntityType
        {
            Name = "ScoreEntry",
            Properties =
            [
                Prop("Rank", "Edm.Int32"),
                Prop("UserId", "Edm.String"),
                Prop("Score", "Edm.Int32"),
                Prop("Rating", "Edm.Int32")
            ]
        },
        new EdmEntityType
        {
            Name = "UserTokenData",
            Properties =
            [
                Prop("TokenId", "Edm.Int32"),
                Prop("SubId", "Edm.Int32"),
                Prop("Level", "Edm.Int32")
            ]
        }
    ];

    private static List<EdmFunctionImport> BuildFunctionImports() =>
    [
        Func("DecreaseConsumables", "POST", null),
        Func("IncreaseConsumables", "POST", null),
        Func("consumables", "POST", null),
        Func("transactions", "POST", null),
        Func("CreateCompetition", "GET", null,
            Param("fromId", "Edm.String"),
            Param("participants", "Edm.String"),
            Param("contractId", "Edm.String"),
            Param("competitionLength", "Edm.Int32"),
            Param("allowInvites", "Edm.Boolean")),
        Func("ExecuteWalletTransaction", "GET", null,
            Param("amount", "Edm.Int32"),
            Param("userId", "Edm.String"),
            Param("tokenId", "Edm.Int32"),
            Param("subId", "Edm.Int32"),
            Param("level", "Edm.Int32")),
        Func("GetAverageScores", "GET", "Collection(Edm.String)",
            Param("leaderboardtype", "Edm.Int32"),
            Param("leaderboardid", "Edm.String"),
            Param("userid", "Edm.String")),
        Func("GetDeadliestAverageScores", "GET", "Collection(Edm.String)",
            Param("userid", "Edm.String")),
        Func("GetDeadliestScores", "GET", $"Collection({SchemaNs}.ScoreEntry)",
            Param("filter", "Edm.Int32"),
            Param("startindex", "Edm.Int32"),
            Param("range", "Edm.Int32"),
            Param("userid", "Edm.String")),
        Func("GetFeaturedContract", "GET", $"{SchemaNs}.Contract",
            Param("levelindex", "Edm.Int32"),
            Param("userid", "Edm.String")),
        Func("GetMessages", "GET", $"Collection({SchemaNs}.Message)",
            Param("userId", "Edm.String"),
            Param("tabgroup", "Edm.Int32"),
            Param("languageId", "Edm.String"),
            Param("skip", "Edm.Int32"),
            Param("limit", "Edm.Int32")),
        Func("GetNewMessageCount", "GET", null,
            Param("userId", "Edm.String")),
        Func("GetPopularAverageScores", "GET", "Collection(Edm.String)",
            Param("userid", "Edm.String")),
        Func("GetPopularScores", "GET", $"Collection({SchemaNs}.ScoreEntry)",
            Param("filter", "Edm.Int32"),
            Param("startindex", "Edm.Int32"),
            Param("range", "Edm.Int32"),
            Param("userid", "Edm.String")),
        Func("GetRichestAverageScores", "GET", "Collection(Edm.String)",
            Param("userid", "Edm.String")),
        Func("GetRichestScores", "GET", $"Collection({SchemaNs}.ScoreEntry)",
            Param("filter", "Edm.Int32"),
            Param("startindex", "Edm.Int32"),
            Param("range", "Edm.Int32"),
            Param("userid", "Edm.String")),
        Func("GetScoreComparison", "GET", $"{SchemaNs}.ScoreComparison",
            Param("leaderboardtype", "Edm.Int32"),
            Param("leaderboardid", "Edm.String"),
            Param("userid", "Edm.String")),
        Func("GetScores", "GET", $"Collection({SchemaNs}.ScoreEntry)",
            Param("leaderboardtype", "Edm.Int32"),
            Param("leaderboardid", "Edm.String"),
            Param("filter", "Edm.Int32"),
            Param("startindex", "Edm.Int32"),
            Param("range", "Edm.Int32"),
            Param("userid", "Edm.String")),
        Func("GetUserOverviewData", "GET", $"{SchemaNs}.GetUserOverviewData",
            Param("userid", "Edm.String")),
        Func("GetUserWallet", "GET", null,
            Param("userId", "Edm.String")),
        Func("InviteToCompetition", "GET", null,
            Param("fromId", "Edm.String"),
            Param("participants", "Edm.String"),
            Param("competitionId", "Edm.String")),
        Func("MarkContractAsPlayed", "GET", null,
            Param("userId", "Edm.String"),
            Param("contractId", "Edm.String")),
        Func("MergeUserTokens", "GET", $"Collection({SchemaNs}.UserTokenData)",
            Param("userId", "Edm.String"),
            Param("tokenData", "Edm.String")),
        Func("PutScore", "GET", null,
            Param("leaderboardtype", "Edm.Int32"),
            Param("leaderboardid", "Edm.String"),
            Param("userid", "Edm.String"),
            Param("score", "Edm.Int32"),
            Param("rating", "Edm.Int32")),
        Func("QueueAddContract", "GET", null,
            Param("contractid", "Edm.String"),
            Param("userid", "Edm.String")),
        Func("QueueRemoveContract", "GET", null,
            Param("contractid", "Edm.String"),
            Param("userid", "Edm.String")),
        Func("ReportContract", "GET", null,
            Param("userid", "Edm.String"),
            Param("contractid", "Edm.String"),
            Param("reason", "Edm.Int32")),
        Func("SearchForContracts2", "GET", $"Collection({SchemaNs}.Contract)",
            Param("view", "Edm.Int32"),
            Param("sort", "Edm.Int32"),
            Param("levelindex", "Edm.Int32"),
            Param("checkpointid", "Edm.Int32"),
            Param("categoryid", "Edm.Int32"),
            Param("difficulty", "Edm.Int32"),
            Param("contractid", "Edm.String"),
            Param("contractname", "Edm.String"),
            Param("startindex", "Edm.Int32"),
            Param("range", "Edm.Int32"),
            Param("userid", "Edm.String")),
        Func("SendTemplatedMessage", "GET", null,
            Param("fromId", "Edm.String"),
            Param("toUserId", "Edm.String"),
            Param("tabgroup", "Edm.Int32"),
            Param("category", "Edm.Int32"),
            Param("templateId", "Edm.Int32"),
            Param("data", "Edm.String")),
        Func("SetMessageReadStatus", "GET", null,
            Param("messageId", "Edm.Int32"),
            Param("isRead", "Edm.Boolean")),
        Func("UpdateContractLikeDislikes", "GET", null,
            Param("fromUserId", "Edm.String"),
            Param("contractId", "Edm.String"),
            Param("likesIncrement", "Edm.Int32"),
            Param("dislikesIncrement", "Edm.Int32")),
        Func("UpdateDLCInfo", "GET", null,
            Param("dlctokens", "Edm.String"),
            Param("userid", "Edm.String")),
        Func("UpdateUserInfo", "GET", null,
            Param("userid", "Edm.String"),
            Param("displayName", "Edm.String"),
            Param("country", "Edm.Int32"),
            Param("friends", "Edm.String")),
        Func("UpdateUserProfileChallenges", "GET", null,
            Param("userid", "Edm.String"),
            Param("data", "Edm.String")),
        Func("UpdateUserProfileGameStats", "GET", null,
            Param("userid", "Edm.String"),
            Param("data", "Edm.String")),
        Func("UpdateUserProfileLevelProgression", "GET", null,
            Param("userid", "Edm.String"),
            Param("data", "Edm.String")),
        Func("UpdateUserProfileSpecialRatings", "GET", null,
            Param("userid", "Edm.String"),
            Param("data", "Edm.String")),
        Func("UploadContract", "GET", null,
            Param("levelIndex", "Edm.Int32"),
            Param("checkpointIndex", "Edm.Int32"),
            Param("difficulty", "Edm.Int32"),
            Param("exitId", "Edm.Int32"),
            Param("userId", "Edm.String"),
            Param("title", "Edm.String"),
            Param("description", "Edm.String"),
            Param("score", "Edm.Int32"),
            Param("startingweapontoken", "Edm.Int32"),
            Param("startingoutfittoken", "Edm.Int32"),
            Param("competitionParticipants", "Edm.String"),
            Param("competitionAllowInvites", "Edm.Boolean"),
            Param("competitionDuration", "Edm.Int32"),
            Param("targetsJson", "Edm.String"),
            Param("restrictionsJson", "Edm.String"),
            Param("metacategoriesJson", "Edm.String"))
    ];
}
