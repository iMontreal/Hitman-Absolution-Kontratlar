using HMA.ContractsServer.Models;
using HMA.ContractsServer.Services;
using Microsoft.AspNetCore.Mvc;

namespace HMA.ContractsServer.Controllers;

[Route("hm5")]
public sealed class HitmanController(ContractsStore store) : ControllerBase
{
    private static readonly OSMetadata CachedMetadata = MetadataBuilder.Build();

    private JsonResult JsonGeneric<T>(T data) => new(new ODataEnvelope<T> { Data = data });

    private JsonResult JsonEntry<T>(T? data) => new(new ODataEnvelope<ODataEntry<T>>
    {
        Data = new ODataEntry<T> { Results = data }
    });

    private JsonResult JsonFeed<T>(List<T> data) => new(new ODataEnvelope<ODataFeed<T>>
    {
        Data = new ODataFeed<T> { Results = data, Count = data.Count }
    });

    private JsonResult JsonOpValue<T>(T value) => new(new ODataEnvelope<ODataKeyValue<T>>
    {
        Data = new ODataKeyValue<T> { Key = value }
    });

    [HttpGet("os_getStatus")]
    public IActionResult OsGetStatus()
    {
        store.LogEvent("Game connected: os_getStatus");
        return JsonGeneric(new OSStatusDto
        {
            ClientIP = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "127.0.0.1"
        });
    }

    [HttpGet("$os_metadata")]
    public IActionResult OsMetadata()
    {
        store.LogEvent("Game requested $os_metadata");
        return JsonGeneric(CachedMetadata);
    }

    [HttpPost("AddMetrics")]
    public async Task<IActionResult> AddMetrics()
    {
        await Request.Body.CopyToAsync(Stream.Null);
        return Ok();
    }

    [HttpGet("UpdateUserInfo")]
    public IActionResult UpdateUserInfo([FromQuery] UpdateUserInfoQuery q)
    {
        store.UpdateUserInfo(q.UserId, q.DisplayName, q.Country, q.Friends);
        return Ok();
    }

    [HttpGet("UpdateDLCInfo")]
    public IActionResult UpdateDlcInfo([FromQuery] UpdateDlcInfoQuery q)
    {
        store.UpdateDlcInfo(q.UserId, q.DlcTokens);
        return Ok();
    }

    [HttpGet("GetUserWallet")]
    public IActionResult GetUserWallet([FromQuery] UserIdQuery q)
        => JsonOpValue(store.GetWallet(q.UserId));

    [HttpGet("ExecuteWalletTransaction")]
    public IActionResult ExecuteWalletTransaction([FromQuery] ExecuteWalletTransactionQuery q)
        => JsonOpValue(store.ExecuteWalletTransaction(q.UserId, q.Amount, q.TokenId, q.SubId, q.Level));

    [HttpGet("MergeUserTokens")]
    public IActionResult MergeUserTokens([FromQuery] MergeUserTokensQuery q)
        => JsonFeed(store.MergeUserTokens(q.UserId, q.TokenData));

    [HttpGet("GetUserOverviewData")]
    public IActionResult GetUserOverviewData([FromQuery] UserIdLowerQuery q)
        => JsonEntry(store.GetUserOverview(q.UserId));

    [HttpGet("GetNewMessageCount")]
    public IActionResult GetNewMessageCount([FromQuery] UserIdQuery q)
        => JsonOpValue(0);

    [HttpGet("GetMessages")]
    public IActionResult GetMessages()
        => JsonFeed(new List<MessageDto>());

    [HttpGet("SetMessageReadStatus")]
    public IActionResult SetMessageReadStatus() => Ok();

    [HttpGet("SendTemplatedMessage")]
    public IActionResult SendTemplatedMessage() => Ok();

    [HttpGet("UploadContract")]
    public IActionResult UploadContract([FromQuery] UploadContractQuery q)
    {
        store.UploadContract(
            q.UserId,
            q.Title,
            q.Description,
            q.LevelIndex,
            q.CheckpointIndex,
            q.Difficulty,
            q.ExitId,
            q.Score,
            q.StartingWeaponToken,
            q.StartingOutfitToken,
            q.Targets,
            q.Restrictions,
            q.Metacategories);
        return Ok();
    }

    [HttpGet("SearchForContracts2")]
    public IActionResult SearchForContracts2([FromQuery] SearchForContracts2Query q)
    {
        var results = store.SearchContracts(
            q.UserId,
            q.View,
            q.Sort,
            q.LevelIndex,
            q.CheckpointId,
            q.Difficulty,
            q.ContractId,
            q.ContractName,
            q.StartIndex,
            q.Range);
        return JsonFeed(results);
    }

    [HttpGet("GetFeaturedContract")]
    public IActionResult GetFeaturedContract([FromQuery] GetFeaturedContractQuery q)
        => JsonEntry(store.GetFeaturedContract(q.UserId, q.LevelIndex));

    [HttpGet("MarkContractAsPlayed")]
    public IActionResult MarkContractAsPlayed([FromQuery] MarkContractPlayedQuery q)
    {
        store.MarkContractAsPlayed(q.UserId, q.ContractId);
        return Ok();
    }

    [HttpGet("PutScore")]
    public IActionResult PutScore([FromQuery] PutScoreQuery q)
        => JsonOpValue(store.PutScore(q.UserId, q.LeaderboardId, q.Score, q.Rating));

    [HttpGet("GetScores")]
    public IActionResult GetScores([FromQuery] GetScoresQuery q)
        => JsonFeed(store.GetLeaderboardScores(q.LeaderboardId, q.StartIndex, q.Range));

    [HttpGet("GetDeadliestScores")]
    public IActionResult GetDeadliestScores([FromQuery] BaseScoresQuery q)
        => JsonFeed(store.GetSpecialScores("deadliest", q.StartIndex, q.Range));

    [HttpGet("GetPopularScores")]
    public IActionResult GetPopularScores([FromQuery] BaseScoresQuery q)
        => JsonFeed(store.GetSpecialScores("popular", q.StartIndex, q.Range));

    [HttpGet("GetRichestScores")]
    public IActionResult GetRichestScores([FromQuery] BaseScoresQuery q)
        => JsonFeed(store.GetSpecialScores("richest", q.StartIndex, q.Range));

    [HttpGet("GetAverageScores")]
    public IActionResult GetAverageScores([FromQuery] GetAverageScoresQuery q)
        => JsonGeneric(store.GetAverageScores(q.UserId, q.LeaderboardId));

    [HttpGet("GetDeadliestAverageScores")]
    [HttpGet("GetPopularAverageScores")]
    [HttpGet("GetRichestAverageScores")]
    public IActionResult GetSpecialAverageScores([FromQuery] UserIdLowerQuery q)
        => JsonGeneric(store.GetAverageScores(q.UserId, null));

    [HttpGet("GetScoreComparison")]
    public IActionResult GetScoreComparison([FromQuery] GetScoreComparisonQuery q)
        => JsonEntry(store.GetScoreComparison(q.UserId, q.LeaderboardId));

    [HttpGet("QueueAddContract")]
    public IActionResult QueueAddContract([FromQuery] QueueContractQuery q)
    {
        store.QueueUpdate(q.UserId, q.ContractId, add: true);
        return Ok();
    }

    [HttpGet("QueueRemoveContract")]
    public IActionResult QueueRemoveContract([FromQuery] QueueContractQuery q)
    {
        store.QueueUpdate(q.UserId, q.ContractId, add: false);
        return Ok();
    }

    [HttpGet("UpdateContractLikeDislikes")]
    public IActionResult UpdateContractLikeDislikes([FromQuery] UpdateLikesQuery q)
    {
        store.UpdateLikesDislikes(q.ContractId, q.LikesIncrement, q.DislikesIncrement);
        return Ok();
    }

    [HttpGet("ReportContract")]
    public IActionResult ReportContract() => Ok();

    [HttpGet("CreateCompetition")]
    public IActionResult CreateCompetition() => Ok();

    [HttpGet("InviteToCompetition")]
    public IActionResult InviteToCompetition() => Ok();

    [HttpGet("UpdateUserProfileChallenges")]
    public IActionResult UpdateUserProfileChallenges([FromQuery] UserProfileBlobQuery q)
    {
        store.UpdateUserProfileBlob(q.UserId, "challenges", q.Data);
        return Ok();
    }

    [HttpGet("UpdateUserProfileGameStats")]
    public IActionResult UpdateUserProfileGameStats([FromQuery] UserProfileBlobQuery q)
    {
        store.UpdateUserProfileBlob(q.UserId, "gamestats", q.Data);
        return Ok();
    }

    [HttpGet("UpdateUserProfileLevelProgression")]
    public IActionResult UpdateUserProfileLevelProgression([FromQuery] UserProfileBlobQuery q)
    {
        store.UpdateUserProfileBlob(q.UserId, "levelprogression", q.Data);
        return Ok();
    }

    [HttpGet("UpdateUserProfileSpecialRatings")]
    public IActionResult UpdateUserProfileSpecialRatings([FromQuery] UserProfileBlobQuery q)
    {
        store.UpdateUserProfileBlob(q.UserId, "specialratings", q.Data);
        return Ok();
    }

    [AcceptVerbs("GET", "POST")]
    [Route("{*endpoint}")]
    public IActionResult Fallback(string endpoint)
    {
        store.LogEvent($"Unmapped hm5 endpoint: {Request.Method} /hm5/{endpoint}");
        if (endpoint.StartsWith("get", StringComparison.OrdinalIgnoreCase) ||
            endpoint.StartsWith("search", StringComparison.OrdinalIgnoreCase))
        {
            return JsonGeneric(new object());
        }
        return Ok();
    }

    public sealed class UserIdQuery
    {
        [NormalizedString("userId")]
        public string UserId { get; set; } = string.Empty;
    }

    public sealed class UserIdLowerQuery
    {
        [NormalizedString("userid")]
        public string UserId { get; set; } = string.Empty;
    }

    public sealed class UpdateUserInfoQuery
    {
        [NormalizedString("userid")]
        public string UserId { get; set; } = string.Empty;

        [NormalizedString("displayName")]
        public string DisplayName { get; set; } = string.Empty;

        public int Country { get; set; }

        [SplitNormalizedString("friends")]
        public List<string> Friends { get; set; } = [];
    }

    public sealed class UpdateDlcInfoQuery
    {
        [SplitNormalizedString("dlctokens")]
        public List<string> DlcTokens { get; set; } = [];

        [NormalizedString("userid")]
        public string UserId { get; set; } = string.Empty;
    }

    public sealed class ExecuteWalletTransactionQuery
    {
        public int Amount { get; set; }

        [NormalizedString("userId")]
        public string UserId { get; set; } = string.Empty;

        public int TokenId { get; set; }
        public int SubId { get; set; }
        public int Level { get; set; }
    }

    public sealed class MergeUserTokensQuery
    {
        [NormalizedString("userId")]
        public string UserId { get; set; } = string.Empty;

        [NormalizedJson("tokenData")]
        public List<UserTokenDataDto>? TokenData { get; set; }
    }

    public sealed class UploadContractQuery
    {
        public int LevelIndex { get; set; }
        public int CheckpointIndex { get; set; }
        public int Difficulty { get; set; }
        public int ExitId { get; set; }

        [NormalizedString("userId")]
        public string UserId { get; set; } = string.Empty;

        [NormalizedString("title")]
        public string Title { get; set; } = string.Empty;

        [NormalizedString("description")]
        public string Description { get; set; } = string.Empty;

        public int Score { get; set; }
        public int StartingWeaponToken { get; set; }
        public int StartingOutfitToken { get; set; }

        [NormalizedJson("targetsJson")]
        public List<TargetDto>? Targets { get; set; }

        [NormalizedJson("restrictionsJson")]
        public List<int>? Restrictions { get; set; }

        [NormalizedJson("metacategoriesJson")]
        public List<int>? Metacategories { get; set; }
    }

    public sealed class SearchForContracts2Query
    {
        public int View { get; set; }
        public int Sort { get; set; }
        public int LevelIndex { get; set; } = -1;
        public int CheckpointId { get; set; } = -1;
        public int CategoryId { get; set; } = -1;
        public int Difficulty { get; set; } = -1;

        [NormalizedString("contractid")]
        public string ContractId { get; set; } = string.Empty;

        [NormalizedString("contractname")]
        public string ContractName { get; set; } = string.Empty;

        public int StartIndex { get; set; }
        public int Range { get; set; } = 10;

        [NormalizedString("userid")]
        public string UserId { get; set; } = string.Empty;
    }

    public sealed class GetFeaturedContractQuery
    {
        public int LevelIndex { get; set; } = -1;

        [NormalizedString("userid")]
        public string UserId { get; set; } = string.Empty;
    }

    public sealed class MarkContractPlayedQuery
    {
        [NormalizedString("userId")]
        public string UserId { get; set; } = string.Empty;

        [NormalizedString("contractId")]
        public string ContractId { get; set; } = string.Empty;
    }

    public sealed class PutScoreQuery
    {
        public int LeaderboardType { get; set; }

        [NormalizedString("leaderboardid")]
        public string LeaderboardId { get; set; } = string.Empty;

        [NormalizedString("userid")]
        public string UserId { get; set; } = string.Empty;

        public int Score { get; set; }
        public int Rating { get; set; }
    }

    public class BaseScoresQuery
    {
        public int Filter { get; set; }
        public int StartIndex { get; set; }
        public int Range { get; set; } = 10;

        [NormalizedString("userid")]
        public string UserId { get; set; } = string.Empty;
    }

    public sealed class GetScoresQuery : BaseScoresQuery
    {
        public int LeaderboardType { get; set; }

        [NormalizedString("leaderboardid")]
        public string LeaderboardId { get; set; } = string.Empty;
    }

    public sealed class GetAverageScoresQuery
    {
        public int LeaderboardType { get; set; }

        [NormalizedString("leaderboardid")]
        public string LeaderboardId { get; set; } = string.Empty;

        [NormalizedString("userid")]
        public string UserId { get; set; } = string.Empty;
    }

    public sealed class GetScoreComparisonQuery
    {
        public int LeaderboardType { get; set; }

        [NormalizedString("leaderboardid")]
        public string LeaderboardId { get; set; } = string.Empty;

        [NormalizedString("userid")]
        public string UserId { get; set; } = string.Empty;
    }

    public sealed class QueueContractQuery
    {
        [NormalizedString("contractid")]
        public string ContractId { get; set; } = string.Empty;

        [NormalizedString("userid")]
        public string UserId { get; set; } = string.Empty;
    }

    public sealed class UpdateLikesQuery
    {
        [NormalizedString("fromUserId")]
        public string FromUserId { get; set; } = string.Empty;

        [NormalizedString("contractId")]
        public string ContractId { get; set; } = string.Empty;

        public int LikesIncrement { get; set; }
        public int DislikesIncrement { get; set; }
    }

    public sealed class UserProfileBlobQuery
    {
        [NormalizedString("userid")]
        public string UserId { get; set; } = string.Empty;

        [NormalizedString("data")]
        public string Data { get; set; } = string.Empty;
    }
}
