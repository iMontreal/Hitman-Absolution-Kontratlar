using System.Net;
using System.Text;
using System.Text.Json;
using HMA.ContractsServer;
using HMA.ContractsServer.Services;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;

static void Assert(bool condition, string message)
{
    if (!condition)
    {
        throw new InvalidOperationException($"ASSERTION FAILED: {message}");
    }
}

var tempData = Path.Combine(Path.GetTempPath(), $"hma_srv_test_{Guid.NewGuid():N}");
Directory.CreateDirectory(tempData);

try
{
    var app = ServerHostBuilder.BuildApp([], dataDir: tempData, listenUrlOverride: "http://127.0.0.1:0");
    await app.StartAsync();

    var addresses = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses;
    var baseUrl = addresses.First().TrimEnd('/');
    using var http = new HttpClient { BaseAddress = new Uri(baseUrl) };

    // 1. os_getStatus
    var statusJson = await http.GetStringAsync("/hm5/os_getStatus");
    using (var doc = JsonDocument.Parse(statusJson))
    {
        var ip = doc.RootElement.GetProperty("d").GetProperty("ClientIP").GetString();
        Assert(!string.IsNullOrWhiteSpace(ip), "os_getStatus ClientIP missing");
    }
    Console.WriteLine("[PASS] GET /hm5/os_getStatus");

    // 2. $os_metadata
    var metaJson = await http.GetStringAsync("/hm5/$os_metadata");
    using (var doc = JsonDocument.Parse(metaJson))
    {
        var schema = doc.RootElement.GetProperty("d").GetProperty("Schemas")[0];
        Assert(schema.GetProperty("Namespace").GetString() == "HM5", "Namespace must be HM5");
        var usageEnabled = doc.RootElement.GetProperty("d").GetProperty("ClientConfiguration")
            .GetProperty("UsageTrackingEnabled").GetString();
        Assert(usageEnabled == "false", "Boolean must serialize as string 'false'");
    }
    Console.WriteLine("[PASS] GET /hm5/$os_metadata");

    // 2b. Empty GetFeaturedContract and GetAverageScores shapes
    var emptyFeatured = await http.GetStringAsync($"/hm5/GetFeaturedContract?levelindex=99&userid='76561198000000001'");
    Assert(emptyFeatured == "{\"d\":{}}", $"Expected empty entry {{\"d\":{{}}}}, got {emptyFeatured}");
    var avgJson = await http.GetStringAsync($"/hm5/GetAverageScores?leaderboardtype=0&leaderboardid='none'&userid='76561198000000001'");
    Assert(avgJson == "{\"d\":[\"0\",\"0\",\"0\",\"0\"]}", $"Expected stringified average array, got {avgJson}");

    // 3. UpdateUserInfo & GetUserWallet (verifies no Task<int> serialization bug)
    const string uid = "76561198000000001";
    var resUser = await http.GetAsync($"/hm5/UpdateUserInfo?userid='{uid}'&displayName='Agent47'&country=1&friends='76561198000000002;76561198000000003'");
    Assert(resUser.StatusCode == HttpStatusCode.OK, "UpdateUserInfo status");

    var walletJson = await http.GetStringAsync($"/hm5/GetUserWallet?userId='{uid}'");
    using (var doc = JsonDocument.Parse(walletJson))
    {
        Assert(doc.RootElement.GetProperty("d").GetProperty("Key").GetString() == "0", $"Expected string '0', got {walletJson}");
    }
    Console.WriteLine("[PASS] UpdateUserInfo + GetUserWallet string serialization");

    // 4. UploadContract with single-quoted JSON parameters
    var targetsJson = Uri.EscapeDataString("[{\"Name\":\"Target Alpha\",\"WeaponToken\":101,\"OutfitToken\":202,\"AmmoType\":0,\"SpecialSituation\":0}]");
    var restrictionsJson = Uri.EscapeDataString("[1,3]");
    var metaCatJson = Uri.EscapeDataString("[0]");
    var uploadUrl = $"/hm5/UploadContract?levelIndex=1&checkpointIndex=10&difficulty=2&exitId=1&userId='{uid}'&title='Chinatown%20Test'&description='Clean%20run'&score=125000&startingweapontoken=101&startingoutfittoken=202&targetsJson='{targetsJson}'&restrictionsJson='{restrictionsJson}'&metacategoriesJson='{metaCatJson}'";
    var uploadRes = await http.GetAsync(uploadUrl);
    Assert(uploadRes.StatusCode == HttpStatusCode.OK, "UploadContract status");

    // 5. SearchForContracts2
    var searchJson = await http.GetStringAsync($"/hm5/SearchForContracts2?view=0&sort=0&levelindex=-1&checkpointid=-1&categoryid=-1&difficulty=-1&contractid=''&contractname=''&startindex=0&range=10&userid='{uid}'");
    string contractId;
    using (var doc = JsonDocument.Parse(searchJson))
    {
        var d = doc.RootElement.GetProperty("d");
        Assert(d.GetProperty("__count").GetString() == "1", $"Expected __count='1', got {searchJson}");
        var item = d.GetProperty("results")[0];
        contractId = item.GetProperty("_id").GetString()!;
        Assert(item.GetProperty("Title").GetString() == "Chinatown Test", "Title mismatch");
        Assert(item.GetProperty("UserName").GetString() == "Agent47", "UserName mismatch");
        var innerTargets = item.GetProperty("Targets").GetString()!;
        using var tdoc = JsonDocument.Parse(innerTargets);
        Assert(tdoc.RootElement.GetProperty("Targets")[0].GetProperty("Name").GetString() == "Target Alpha", "Nested Targets mismatch");
    }
    Console.WriteLine("[PASS] UploadContract + SearchForContracts2");

    // 6. MarkContractAsPlayed + PutScore + ExecuteWalletTransaction + MergeUserTokens
    Assert((await http.GetAsync($"/hm5/MarkContractAsPlayed?userId='{uid}'&contractId='{contractId}'")).IsSuccessStatusCode, "MarkPlayed");
    var putJson = await http.GetStringAsync($"/hm5/PutScore?leaderboardtype=0&leaderboardid='{contractId}'&userid='{uid}'&score=150000&rating=5");
    using (var doc = JsonDocument.Parse(putJson))
    {
        Assert(doc.RootElement.GetProperty("d").GetProperty("Key").GetString() == "25000", $"Expected diff '25000', got {putJson}");
    }

    var buyJson = await http.GetStringAsync($"/hm5/ExecuteWalletTransaction?amount=50000&userId='{uid}'&tokenId=42&subId=1&level=2");
    using (var doc = JsonDocument.Parse(buyJson))
    {
        Assert(doc.RootElement.GetProperty("d").GetProperty("Key").GetString() == "100000", $"Expected wallet '100000', got {buyJson}");
    }

    var mergeInput = Uri.EscapeDataString("[{\"TokenId\":99,\"SubId\":0,\"Level\":1}]");
    var mergeJson = await http.GetStringAsync($"/hm5/MergeUserTokens?userId='{uid}'&tokenData='{mergeInput}'");
    using (var doc = JsonDocument.Parse(mergeJson))
    {
        Assert(doc.RootElement.GetProperty("d").GetProperty("__count").GetString() == "2", $"Expected 2 tokens, got {mergeJson}");
    }
    Console.WriteLine("[PASS] PutScore + ExecuteWalletTransaction + MergeUserTokens");

    // 7. Queue, Likes, ScoreComparison, Overview, AddMetrics without Content-Type
    Assert((await http.GetAsync($"/hm5/QueueAddContract?contractid='{contractId}'&userid='{uid}'")).IsSuccessStatusCode, "QueueAdd");
    var qSearch = await http.GetStringAsync($"/hm5/SearchForContracts2?view=10&sort=0&levelindex=-1&checkpointid=-1&categoryid=-1&difficulty=-1&contractid=''&contractname=''&startindex=0&range=10&userid='{uid}'");
    using (var doc = JsonDocument.Parse(qSearch))
    {
        Assert(doc.RootElement.GetProperty("d").GetProperty("__count").GetString() == "1", "Queue view should contain contract");
    }

    Assert((await http.GetAsync($"/hm5/UpdateContractLikeDislikes?fromUserId='{uid}'&contractId='{contractId}'&likesIncrement=1&dislikesIncrement=0")).IsSuccessStatusCode, "Likes");
    var compJson = await http.GetStringAsync($"/hm5/GetScoreComparison?leaderboardtype=0&leaderboardid='{contractId}'&userid='{uid}'");
    using (var doc = JsonDocument.Parse(compJson))
    {
        Assert(doc.RootElement.GetProperty("d").GetProperty("results").GetProperty("FriendScore").GetString() == "150000", "ScoreComparison mismatch");
    }

    using var rawContent = new ByteArrayContent(Encoding.UTF8.GetBytes("{\"metrics\":[]}"));
    var metricsRes = await http.PostAsync("/hm5/AddMetrics", rawContent);
    Assert(metricsRes.StatusCode == HttpStatusCode.OK, "AddMetrics without Content-Type must return 200 OK");
    Console.WriteLine("[PASS] Queue + Likes + ScoreComparison + AddMetrics");

    // 8. Hub-format contract import + Dashboard API + Persistence reload check
    const string hubJson = """
    {
      "_id": "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa",
      "DisplayId": "Hub Sample Contract",
      "LevelIndex": "8",
      "CheckpointIndex": "10",
      "Difficulty": "2",
      "ExitId": "0",
      "UserId": "76561198358420396",
      "UserName": "Dadmehr47",
      "UserScore": "282558",
      "Title": "Hub Sample Contract",
      "Description": "Imported hub format check",
      "StartingWeaponToken": "1575676105",
      "StartingOutfitToken": "-947477428",
      "Targets": "{\"Targets\":[{\"Name\":\"Irene Surber\",\"WeaponToken\":-754865597,\"OutfitToken\":-947477428,\"AmmoType\":8,\"SpecialSituation\":0}]}",
      "Restrictions": "{\"Restrictions\":[0,4,1]}",
      "Created": 1796500027.0
    }
    """;
    using var importBody = new StringContent(JsonSerializer.Serialize(new { Json = hubJson }), Encoding.UTF8, "application/json");
    var importRes = await http.PostAsync("/api/contracts/import", importBody);
    Assert(importRes.StatusCode == HttpStatusCode.OK, "Hub contract import");

    var dashRes = await http.GetAsync("/");
    Assert(dashRes.StatusCode == HttpStatusCode.OK, "Dashboard HTML");
    await app.StopAsync();

    var reloadedStore = new ContractsStore(tempData);
    Assert(reloadedStore.ListAllContracts().Count == 2, "Reloaded contract count");
    Assert(reloadedStore.GetWallet(uid) == 100000, "Reloaded wallet persistence");
    Console.WriteLine("[PASS] Hub import + Persistence verified across store reload");
}
finally
{
    if (Directory.Exists(tempData))
    {
        Directory.Delete(tempData, recursive: true);
    }
}
