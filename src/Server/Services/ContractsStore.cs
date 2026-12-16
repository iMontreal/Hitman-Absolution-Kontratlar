using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using HMA.ContractsServer.Models;

namespace HMA.ContractsServer.Services;

public enum RewardMode
{
    EveryCompletion = 0,
    BestScoreDelta = 1
}

public sealed class ServerConfig
{
    public const int MaxMoney = 999_999_999;

    public string ListenUrl { get; set; } = "http://127.0.0.1:40147";
    public int StartMoney { get; set; } = 0;
    public bool UnlimitedMoney { get; set; } = false;
    public int UnlimitedAmount { get; set; } = MaxMoney;
    public RewardMode RewardMode { get; set; } = RewardMode.EveryCompletion;
    public double RewardMultiplier { get; set; } = 1.0;
    public string CommunityHubUrl { get; set; } = "https://hitman-absolution-contracts-hub.www-dadmehr47.workers.dev";
}

public sealed class PlayedContractRecord
{
    public int Plays { get; set; }
    public int BestScore { get; set; }
    public int Rating { get; set; }
}

public sealed class UserProfileRecord
{
    public string UserId { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public int Country { get; set; }
    public int WalletAmount { get; set; }
    public int TotalEarnings { get; set; }
    public int ContractsCreated { get; set; }
    public Dictionary<string, PlayedContractRecord> PlayedContracts { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public HashSet<string> ContractQueue { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public HashSet<string> Friends { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public List<UserTokenDataDto> Tokens { get; set; } = [];
    public List<string> DlcTokens { get; set; } = [];
    public JsonElement? Challenges { get; set; }
    public JsonElement? LevelProgression { get; set; }
    public JsonElement? SpecialRatings { get; set; }
    public JsonElement? GameStats { get; set; }
}

public sealed class StoredContract
{
    public string Id { get; set; } = string.Empty;
    public string Title { get; set; } = "Contract";
    public string Description { get; set; } = string.Empty;
    public string UserId { get; set; } = string.Empty;
    public string UserName { get; set; } = string.Empty;
    public int LevelIndex { get; set; }
    public int CheckpointIndex { get; set; }
    public int Difficulty { get; set; }
    public int ExitId { get; set; }
    public int StartingWeaponToken { get; set; }
    public int StartingOutfitToken { get; set; }
    public int CreatorScore { get; set; }
    public int Likes { get; set; }
    public int Dislikes { get; set; }
    public int Plays { get; set; }
    public long CreatedUnixMs { get; set; }
    public List<TargetDto> Targets { get; set; } = [];
    public List<int> Restrictions { get; set; } = [];
    public List<int> Metacategories { get; set; } = [];
}

public sealed class ScoreBoardRecord
{
    public string UserId { get; set; } = string.Empty;
    public int Score { get; set; }
    public int Rating { get; set; }
}

public sealed class ActivityEntry
{
    public required string Timestamp { get; init; }
    public required string Message { get; init; }
}

/// Thread-safe JSON file store for local Contracts mode state.
public sealed class ContractsStore
{
    private static readonly JsonSerializerOptions StoreJsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    private readonly object _lock = new();
    private readonly string _dataDir;
    private readonly string _contractsDir;
    private readonly string _configPath;
    private readonly string _usersPath;
    private readonly string _scoresPath;

    private readonly Dictionary<string, StoredContract> _contracts = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, UserProfileRecord> _users = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Dictionary<string, ScoreBoardRecord>> _scores = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<ActivityEntry> _activity = [];

    private ServerConfig _config = new();

    public ContractsStore(string? dataDir = null)
    {
        _dataDir = string.IsNullOrWhiteSpace(dataDir)
            ? Path.Combine(AppContext.BaseDirectory, "Data")
            : Path.GetFullPath(dataDir);
        _contractsDir = Path.Combine(_dataDir, "Contracts");
        _configPath = Path.Combine(_dataDir, "config.json");
        _usersPath = Path.Combine(_dataDir, "users.json");
        _scoresPath = Path.Combine(_dataDir, "scores.json");

        Directory.CreateDirectory(_dataDir);
        Directory.CreateDirectory(_contractsDir);
        LoadAll();
    }

    public string DataDirectory => _dataDir;

    public ServerConfig GetConfigSnapshot()
    {
        lock (_lock)
        {
            return new ServerConfig
            {
                ListenUrl = _config.ListenUrl,
                StartMoney = _config.StartMoney,
                UnlimitedMoney = _config.UnlimitedMoney,
                UnlimitedAmount = _config.UnlimitedAmount,
                RewardMode = _config.RewardMode,
                RewardMultiplier = _config.RewardMultiplier,
                CommunityHubUrl = _config.CommunityHubUrl
            };
        }
    }

    public ServerConfig UpdateConfig(bool? unlimitedMoney, RewardMode? rewardMode, double? rewardMultiplier)
    {
        lock (_lock)
        {
            if (unlimitedMoney.HasValue)
            {
                _config.UnlimitedMoney = unlimitedMoney.Value;
            }
            if (rewardMode.HasValue)
            {
                _config.RewardMode = rewardMode.Value;
            }
            if (rewardMultiplier.HasValue && double.IsFinite(rewardMultiplier.Value) && rewardMultiplier.Value >= 0.0 && rewardMultiplier.Value <= 100.0)
            {
                _config.RewardMultiplier = rewardMultiplier.Value;
            }
            SaveAtomic(_configPath, _config);
            AddActivity($"Updated config: UnlimitedMoney={_config.UnlimitedMoney}, RewardMode={_config.RewardMode}, Multiplier={_config.RewardMultiplier:0.##}");
            return GetConfigSnapshot();
        }
    }

    public IReadOnlyList<ActivityEntry> GetActivityLog()
    {
        lock (_lock)
        {
            return _activity.ToList();
        }
    }

    public void LogEvent(string message)
    {
        lock (_lock)
        {
            AddActivity(message);
        }
    }

    public int GetWallet(string? userId)
    {
        lock (_lock)
        {
            if (_config.UnlimitedMoney)
            {
                return Math.Clamp(_config.UnlimitedAmount, 0, ServerConfig.MaxMoney);
            }
            return Math.Clamp(GetOrCreateUserLocked(userId).WalletAmount, 0, ServerConfig.MaxMoney);
        }
    }

    public int ExecuteWalletTransaction(string? userId, int amount, int tokenId, int subId, int level)
    {
        lock (_lock)
        {
            var user = GetOrCreateUserLocked(userId);
            if (!_config.UnlimitedMoney && amount > 0)
            {
                user.WalletAmount = Math.Max(0, user.WalletAmount - amount);
            }

            if (tokenId != 0 || subId != 0 || level != 0)
            {
                UpsertTokenLocked(user, new UserTokenDataDto
                {
                    TokenId = tokenId,
                    SubId = subId,
                    Level = level
                });
            }

            SaveUsersLocked();
            AddActivity($"Unlock transaction ({user.DisplayName}): -${amount} -> token={tokenId}:{subId} lv={level}");
            return _config.UnlimitedMoney
                ? Math.Clamp(_config.UnlimitedAmount, 0, ServerConfig.MaxMoney)
                : Math.Clamp(user.WalletAmount, 0, ServerConfig.MaxMoney);
        }
    }

    public List<UserTokenDataDto> MergeUserTokens(string? userId, List<UserTokenDataDto>? incoming)
    {
        lock (_lock)
        {
            var user = GetOrCreateUserLocked(userId);
            if (incoming != null)
            {
                foreach (var t in incoming)
                {
                    UpsertTokenLocked(user, t);
                }
                SaveUsersLocked();
            }
            return user.Tokens.Select(t => new UserTokenDataDto
            {
                TokenId = t.TokenId,
                SubId = t.SubId,
                Level = t.Level
            }).ToList();
        }
    }

    public void UpdateUserInfo(string? userId, string? displayName, int country, IEnumerable<string>? friends)
    {
        lock (_lock)
        {
            var user = GetOrCreateUserLocked(userId);
            if (!string.IsNullOrWhiteSpace(displayName))
            {
                user.DisplayName = displayName;
            }
            user.Country = country;
            if (friends != null)
            {
                foreach (var friend in friends)
                {
                    if (!string.IsNullOrWhiteSpace(friend))
                    {
                        user.Friends.Add(friend);
                    }
                }
            }
            SaveUsersLocked();
            AddActivity($"Player connected: {user.DisplayName} ({user.UserId})");
        }
    }

    public void UpdateDlcInfo(string? userId, IEnumerable<string>? dlcTokens)
    {
        lock (_lock)
        {
            var user = GetOrCreateUserLocked(userId);
            if (dlcTokens != null)
            {
                user.DlcTokens = dlcTokens.Where(x => !string.IsNullOrWhiteSpace(x)).Distinct().ToList();
                SaveUsersLocked();
            }
        }
    }

    public void UpdateUserProfileBlob(string? userId, string kind, string? rawJson)
    {
        if (string.IsNullOrWhiteSpace(rawJson))
        {
            return;
        }
        try
        {
            using var doc = JsonDocument.Parse(rawJson);
            var clone = doc.RootElement.Clone();
            lock (_lock)
            {
                var user = GetOrCreateUserLocked(userId);
                switch (kind)
                {
                    case "challenges":
                        user.Challenges = clone;
                        break;
                    case "levelprogression":
                        user.LevelProgression = clone;
                        break;
                    case "specialratings":
                        user.SpecialRatings = clone;
                        break;
                    case "gamestats":
                        user.GameStats = clone;
                        break;
                }
                SaveUsersLocked();
            }
        }
        catch (JsonException)
        {
            // Ignore malformed telemetry payload from client.
        }
    }

    public GetUserOverviewDataDto GetUserOverview(string? userId)
    {
        lock (_lock)
        {
            var user = GetOrCreateUserLocked(userId);
            var wallet = _config.UnlimitedMoney
                ? Math.Clamp(_config.UnlimitedAmount, 0, ServerConfig.MaxMoney)
                : Math.Clamp(user.WalletAmount, 0, ServerConfig.MaxMoney);
            var createdContracts = _contracts.Values.Where(c => string.Equals(c.UserId, user.UserId, StringComparison.OrdinalIgnoreCase)).ToList();
            var totalLikes = createdContracts.Sum(c => c.Likes);

            var rankedByEarnings = _users.Values.OrderByDescending(u => u.TotalEarnings).ToList();
            var richestRank = rankedByEarnings.FindIndex(u => string.Equals(u.UserId, user.UserId, StringComparison.OrdinalIgnoreCase)) + 1;
            var totalPlays = user.PlayedContracts.Values.Sum(p => p.Plays);

            return new GetUserOverviewDataDto
            {
                WalletAmount = wallet,
                ContractPlays = totalPlays,
                RichestRank = Math.Max(1, richestRank),
                RichestAverage = user.TotalEarnings,
                TrophiesEarned = 0,
                CompetitionPlays = 0,
                DeadliestRank = 1,
                DeadliestAverage = user.PlayedContracts.Values.Sum(p => p.BestScore),
                ContractsCreated = Math.Max(user.ContractsCreated, createdContracts.Count),
                ContractsCreatedLikes = totalLikes,
                PopularRank = 1,
                PopularAverage = totalLikes
            };
        }
    }

    public string UploadContract(
        string? userId,
        string? title,
        string? description,
        int levelIndex,
        int checkpointIndex,
        int difficulty,
        int exitId,
        int score,
        int startingWeaponToken,
        int startingOutfitToken,
        List<TargetDto>? targets,
        List<int>? restrictions,
        List<int>? metacategories)
    {
        lock (_lock)
        {
            var user = GetOrCreateUserLocked(userId);
            var nowMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            var safeTitle = string.IsNullOrWhiteSpace(title) ? "Contract" : title;
            var seed = $"{user.UserId}|{levelIndex}|{checkpointIndex}|{safeTitle}|{nowMs}";
            var id = Convert.ToHexString(SHA1.HashData(Encoding.UTF8.GetBytes(seed))).ToLowerInvariant();

            var stored = new StoredContract
            {
                Id = id,
                Title = safeTitle,
                Description = description ?? string.Empty,
                UserId = user.UserId,
                UserName = string.IsNullOrWhiteSpace(user.DisplayName) ? user.UserId : user.DisplayName,
                LevelIndex = levelIndex,
                CheckpointIndex = checkpointIndex,
                Difficulty = difficulty,
                ExitId = exitId,
                StartingWeaponToken = startingWeaponToken,
                StartingOutfitToken = startingOutfitToken,
                CreatorScore = score,
                CreatedUnixMs = nowMs,
                Targets = targets ?? [],
                Restrictions = restrictions ?? [],
                Metacategories = metacategories ?? []
            };

            _contracts[id] = stored;
            SaveAtomic(Path.Combine(_contractsDir, $"{id}.json"), stored);

            if (!user.PlayedContracts.TryGetValue(id, out var played))
            {
                played = new PlayedContractRecord();
                user.PlayedContracts[id] = played;
            }
            played.BestScore = Math.Max(played.BestScore, score);
            user.ContractsCreated++;
            SaveUsersLocked();

            var board = GetOrCreateScoreBoardLocked(id);
            board[user.UserId] = new ScoreBoardRecord
            {
                UserId = user.UserId,
                Score = score,
                Rating = 0
            };
            SaveScoresLocked();

            AddActivity($"Saved contract '{stored.Title}' ({GetLevelName(stored.LevelIndex, stored.CheckpointIndex)}) id={id[..8]}");
            return id;
        }
    }

    public List<ContractDto> SearchContracts(
        string? userId,
        int view,
        int sort,
        int levelIndex,
        int checkpointId,
        int difficulty,
        string? contractId,
        string? contractName,
        int startIndex,
        int range)
    {
        lock (_lock)
        {
            var user = GetOrCreateUserLocked(userId);
            var safeStart = Math.Max(0, startIndex);
            var safeRange = Math.Clamp(range <= 0 ? 10 : range, 1, 200);

            IEnumerable<StoredContract> query = _contracts.Values.Where(c =>
            {
                if (!string.IsNullOrWhiteSpace(contractId) &&
                    !string.Equals(c.Id, contractId, StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }
                if (levelIndex != -1 && c.LevelIndex != levelIndex)
                {
                    return false;
                }
                if (checkpointId != -1 && c.CheckpointIndex != checkpointId)
                {
                    return false;
                }
                if (difficulty != -1 && c.Difficulty != difficulty)
                {
                    return false;
                }
                if (!string.IsNullOrWhiteSpace(contractName) &&
                    !c.Title.Contains(contractName, StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }

                return view switch
                {
                    0 => true,
                    10 => user.ContractQueue.Contains(c.Id),
                    20 => user.PlayedContracts.ContainsKey(c.Id),
                    50 => string.Equals(c.UserId, user.UserId, StringComparison.OrdinalIgnoreCase),
                    60 => true,
                    70 => user.Friends.Contains(c.UserId) || string.Equals(c.UserId, user.UserId, StringComparison.OrdinalIgnoreCase),
                    _ => true
                };
            });

            query = sort switch
            {
                1 => query.OrderByDescending(c => c.Plays).ThenByDescending(c => c.CreatedUnixMs),
                2 => query.OrderByDescending(c => c.Likes).ThenByDescending(c => c.CreatedUnixMs),
                3 => query.OrderBy(c => c.Title, StringComparer.OrdinalIgnoreCase),
                _ => query.OrderByDescending(c => c.CreatedUnixMs)
            };

            return query
                .Skip(safeStart)
                .Take(safeRange)
                .Select(c => ToContractDtoLocked(c, user))
                .ToList();
        }
    }

    public ContractDto? GetFeaturedContract(string? userId, int levelIndex)
    {
        lock (_lock)
        {
            var user = GetOrCreateUserLocked(userId);
            var candidates = _contracts.Values
                .Where(c => levelIndex == -1 || c.LevelIndex == levelIndex)
                .OrderByDescending(c => c.CreatedUnixMs)
                .ToList();

            var unplayed = candidates.FirstOrDefault(c =>
                !user.PlayedContracts.TryGetValue(c.Id, out var p) || p.Plays == 0);
            var chosen = unplayed ?? candidates.FirstOrDefault();
            return chosen is null ? null : ToContractDtoLocked(chosen, user);
        }
    }

    public void MarkContractAsPlayed(string? userId, string? contractId)
    {
        if (string.IsNullOrWhiteSpace(contractId))
        {
            return;
        }
        lock (_lock)
        {
            var user = GetOrCreateUserLocked(userId);
            if (!user.PlayedContracts.TryGetValue(contractId, out var played))
            {
                played = new PlayedContractRecord();
                user.PlayedContracts[contractId] = played;
            }
            played.Plays++;
            SaveUsersLocked();

            if (_contracts.TryGetValue(contractId, out var contract))
            {
                contract.Plays++;
                SaveAtomic(Path.Combine(_contractsDir, $"{contract.Id}.json"), contract);
            }
        }
    }

    public int PutScore(string? userId, string? leaderboardId, int score, int rating)
    {
        lock (_lock)
        {
            var user = GetOrCreateUserLocked(userId);
            var boardId = string.IsNullOrWhiteSpace(leaderboardId) ? "global" : leaderboardId;
            if (!user.PlayedContracts.TryGetValue(boardId, out var played))
            {
                played = new PlayedContractRecord();
                user.PlayedContracts[boardId] = played;
            }

            var prevBest = played.BestScore;
            var diff = score - prevBest;
            if (score > played.BestScore)
            {
                played.BestScore = score;
            }
            if (rating > 0)
            {
                played.Rating = rating;
            }

            var baseAmount = _config.RewardMode == RewardMode.BestScoreDelta
                ? Math.Max(0, diff)
                : Math.Max(0, score);
            var reward = (int)Math.Min(ServerConfig.MaxMoney, Math.Round(baseAmount * _config.RewardMultiplier));

            user.TotalEarnings = Math.Clamp(user.TotalEarnings + reward, 0, ServerConfig.MaxMoney);
            user.WalletAmount = Math.Clamp(user.WalletAmount + reward, 0, ServerConfig.MaxMoney);
            SaveUsersLocked();

            var board = GetOrCreateScoreBoardLocked(boardId);
            if (!board.TryGetValue(user.UserId, out var existing) || score >= existing.Score)
            {
                board[user.UserId] = new ScoreBoardRecord
                {
                    UserId = user.UserId,
                    Score = Math.Max(score, existing?.Score ?? 0),
                    Rating = rating > 0 ? rating : (existing?.Rating ?? 0)
                };
                SaveScoresLocked();
            }

            AddActivity($"Score submitted ({user.DisplayName}): {score:N0} -> earned ${reward:N0}");
            return diff;
        }
    }

    public List<ScoreEntryDto> GetLeaderboardScores(string? leaderboardId, int startIndex, int range)
    {
        lock (_lock)
        {
            var safeStart = Math.Max(0, startIndex);
            var safeRange = Math.Clamp(range <= 0 ? 10 : range, 1, 100);
            if (string.IsNullOrWhiteSpace(leaderboardId) || !_scores.TryGetValue(leaderboardId, out var board))
            {
                return [];
            }

            return board.Values
                .OrderByDescending(x => x.Score)
                .Skip(safeStart)
                .Take(safeRange)
                .Select((entry, i) => new ScoreEntryDto
                {
                    Rank = safeStart + i + 1,
                    UserId = entry.UserId,
                    Score = entry.Score,
                    Rating = entry.Rating
                })
                .ToList();
        }
    }

    public List<ScoreEntryDto> GetSpecialScores(string category, int startIndex, int range)
    {
        lock (_lock)
        {
            var safeStart = Math.Max(0, startIndex);
            var safeRange = Math.Clamp(range <= 0 ? 10 : range, 1, 100);

            IEnumerable<(string UserId, int Value)> rows = category switch
            {
                "richest" => _users.Values.Select(u => (u.UserId, u.TotalEarnings)),
                "popular" => _users.Values.Select(u => (
                    u.UserId,
                    _contracts.Values
                        .Where(c => string.Equals(c.UserId, u.UserId, StringComparison.OrdinalIgnoreCase))
                        .Sum(c => c.Likes + c.Plays))),
                _ => _users.Values.Select(u => (u.UserId, u.PlayedContracts.Values.Sum(p => p.BestScore)))
            };

            return rows
                .OrderByDescending(r => r.Value)
                .Skip(safeStart)
                .Take(safeRange)
                .Select((r, i) => new ScoreEntryDto
                {
                    Rank = safeStart + i + 1,
                    UserId = r.UserId,
                    Score = r.Value,
                    Rating = 0
                })
                .ToList();
        }
    }

    public List<int> GetAverageScores(string? userId, string? leaderboardId)
    {
        lock (_lock)
        {
            var user = GetOrCreateUserLocked(userId);
            if (!string.IsNullOrWhiteSpace(leaderboardId) && _scores.TryGetValue(leaderboardId, out var board) && board.Count > 0)
            {
                var avg = (int)board.Values.Average(x => (double)x.Score);
                var mine = board.TryGetValue(user.UserId, out var myEntry) ? myEntry.Score : 0;
                return [avg, avg, mine, mine];
            }
            return [0, 0, 0, user.TotalEarnings];
        }
    }

    public ScoreComparisonDto? GetScoreComparison(string? userId, string? leaderboardId)
    {
        lock (_lock)
        {
            if (string.IsNullOrWhiteSpace(leaderboardId))
            {
                return null;
            }
            var user = GetOrCreateUserLocked(userId);
            if (!_scores.TryGetValue(leaderboardId, out var board) || board.Count == 0)
            {
                if (!user.PlayedContracts.TryGetValue(leaderboardId, out var played))
                {
                    return null;
                }
                return new ScoreComparisonDto
                {
                    FriendName = user.UserId,
                    FriendScore = played.BestScore,
                    CountryAverage = played.BestScore,
                    WorldAverage = played.BestScore
                };
            }

            var top = board.Values.OrderByDescending(x => x.Score).First();
            var avg = (int)board.Values.Average(x => (double)x.Score);
            return new ScoreComparisonDto
            {
                FriendName = top.UserId,
                FriendScore = top.Score,
                CountryAverage = avg,
                WorldAverage = avg
            };
        }
    }

    public void QueueUpdate(string? userId, string? contractId, bool add)
    {
        if (string.IsNullOrWhiteSpace(contractId))
        {
            return;
        }
        lock (_lock)
        {
            var user = GetOrCreateUserLocked(userId);
            if (add)
            {
                user.ContractQueue.Add(contractId);
            }
            else
            {
                user.ContractQueue.Remove(contractId);
            }
            SaveUsersLocked();
        }
    }

    public void UpdateLikesDislikes(string? contractId, int likesInc, int dislikesInc)
    {
        if (string.IsNullOrWhiteSpace(contractId))
        {
            return;
        }
        lock (_lock)
        {
            if (_contracts.TryGetValue(contractId, out var c))
            {
                c.Likes = Math.Max(0, c.Likes + likesInc);
                c.Dislikes = Math.Max(0, c.Dislikes + dislikesInc);
                SaveAtomic(Path.Combine(_contractsDir, $"{c.Id}.json"), c);
            }
        }
    }

    public IReadOnlyList<StoredContract> ListAllContracts()
    {
        lock (_lock)
        {
            return _contracts.Values.OrderByDescending(c => c.CreatedUnixMs).ToList();
        }
    }

    public IReadOnlyList<UserProfileRecord> ListUsers()
    {
        lock (_lock)
        {
            return _users.Values.ToList();
        }
    }

    public StoredContract? GetStoredContract(string contractId)
    {
        lock (_lock)
        {
            return _contracts.TryGetValue(contractId, out var c) ? c : null;
        }
    }

    public bool DeleteContract(string contractId)
    {
        lock (_lock)
        {
            if (!_contracts.Remove(contractId))
            {
                return false;
            }
            var path = Path.Combine(_contractsDir, $"{contractId}.json");
            if (File.Exists(path))
            {
                File.Delete(path);
            }
            _scores.Remove(contractId);
            SaveScoresLocked();
            AddActivity($"Deleted contract {contractId}");
            return true;
        }
    }

    public bool ImportContract(string rawJson, out string message)
    {
        try
        {
            using var doc = JsonDocument.Parse(rawJson);
            if (!TryParseAnyContractElement(doc.RootElement, out var parsed, out message) || parsed is null)
            {
                return false;
            }

            lock (_lock)
            {
                _contracts[parsed.Id] = parsed;
                SaveAtomic(Path.Combine(_contractsDir, $"{parsed.Id}.json"), parsed);
                AddActivity($"Imported contract '{parsed.Title}' ({parsed.Id[..Math.Min(8, parsed.Id.Length)]})");
            }
            message = $"Imported '{parsed.Title}'.";
            return true;
        }
        catch (JsonException ex)
        {
            message = $"JSON parse error: {ex.Message}";
            return false;
        }
    }

    public int ImportHubContractsArray(JsonElement contractsArray, int maxCount, bool skipGenericTitle = true)
    {
        if (contractsArray.ValueKind != JsonValueKind.Array)
        {
            return 0;
        }

        var imported = 0;
        foreach (var elem in contractsArray.EnumerateArray())
        {
            if (maxCount > 0 && imported >= maxCount)
            {
                break;
            }
            if (!TryParseAnyContractElement(elem, out var parsed, out _) || parsed is null)
            {
                continue;
            }
            if (skipGenericTitle && string.Equals(parsed.Title, "Contract", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            lock (_lock)
            {
                if (_contracts.ContainsKey(parsed.Id))
                {
                    continue;
                }
                _contracts[parsed.Id] = parsed;
                SaveAtomic(Path.Combine(_contractsDir, $"{parsed.Id}.json"), parsed);
                imported++;
            }
        }

        if (imported > 0)
        {
            AddActivity($"Synced {imported} community contract(s) from hub.");
        }
        return imported;
    }

    private static bool TryParseAnyContractElement(JsonElement el, out StoredContract? contract, out string error)
    {
        contract = null;
        error = string.Empty;
        if (el.ValueKind != JsonValueKind.Object)
        {
            error = "Expected JSON object.";
            return false;
        }

        // Handle both native StoredContract JSON and OSuite/Hub flat contract JSON.
        if (el.TryGetProperty("_id", out _) || el.TryGetProperty("Targets", out var targetsProp) && targetsProp.ValueKind == JsonValueKind.String)
        {
            var id = GetStr(el, "_id") ?? GetStr(el, "Id") ?? string.Empty;
            var title = GetStr(el, "Title") ?? GetStr(el, "DisplayId") ?? string.Empty;
            if (string.IsNullOrWhiteSpace(title) || title.Length > 200)
            {
                error = "Invalid or missing Title.";
                return false;
            }

            var targetsRaw = GetStr(el, "Targets");
            var restrictionsRaw = GetStr(el, "Restrictions");
            List<TargetDto>? targets = null;
            List<int>? restrictions = null;

            if (!string.IsNullOrWhiteSpace(targetsRaw))
            {
                var wrapper = JsonSerializer.Deserialize<TargetsWrapper>(targetsRaw, StoreJsonOptions);
                targets = wrapper?.Targets;
            }
            else if (el.TryGetProperty("Targets", out var arrProp) && arrProp.ValueKind == JsonValueKind.Array)
            {
                targets = JsonSerializer.Deserialize<List<TargetDto>>(arrProp.GetRawText(), StoreJsonOptions);
            }

            if (targets is null || targets.Count == 0 || targets.Count > 20)
            {
                error = "Contract must contain valid Targets.";
                return false;
            }

            if (!string.IsNullOrWhiteSpace(restrictionsRaw))
            {
                var rWrapper = JsonSerializer.Deserialize<RestrictionsWrapper>(restrictionsRaw, StoreJsonOptions);
                restrictions = rWrapper?.Restrictions;
            }
            else if (el.TryGetProperty("Restrictions", out var rArr) && rArr.ValueKind == JsonValueKind.Array)
            {
                restrictions = JsonSerializer.Deserialize<List<int>>(rArr.GetRawText(), StoreJsonOptions);
            }

            var userId = GetStr(el, "UserId") ?? "community";
            var userName = GetStr(el, "UserName") ?? userId;
            var levelIdx = GetInt(el, "LevelIndex", -1);
            var cpIdx = GetInt(el, "CheckpointIndex", -1);
            if (levelIdx < 0 || cpIdx < 0)
            {
                error = "Invalid LevelIndex or CheckpointIndex.";
                return false;
            }

            var score = GetInt(el, "UserScore", GetInt(el, "CreatorScore", GetInt(el, "Score", 0)));
            var createdSec = el.TryGetProperty("Created", out var cr) && cr.TryGetDouble(out var d)
                ? (long)(d * 1000.0)
                : DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

            if (string.IsNullOrWhiteSpace(id))
            {
                var seed = $"{userId}|{levelIdx}|{cpIdx}|{title}|{createdSec}";
                id = Convert.ToHexString(SHA1.HashData(Encoding.UTF8.GetBytes(seed))).ToLowerInvariant();
            }

            contract = new StoredContract
            {
                Id = id,
                Title = title,
                Description = (GetStr(el, "Description") ?? string.Empty)[..Math.Min((GetStr(el, "Description") ?? string.Empty).Length, 1500)],
                UserId = userId,
                UserName = userName,
                LevelIndex = levelIdx,
                CheckpointIndex = cpIdx,
                Difficulty = Math.Clamp(GetInt(el, "Difficulty", 1), 0, 4),
                ExitId = GetInt(el, "ExitId", 0),
                StartingWeaponToken = GetInt(el, "StartingWeaponToken", 0),
                StartingOutfitToken = GetInt(el, "StartingOutfitToken", 0),
                CreatorScore = Math.Max(0, score),
                Likes = Math.Max(0, GetInt(el, "Likes", 0)),
                Dislikes = Math.Max(0, GetInt(el, "Dislikes", 0)),
                Plays = Math.Max(0, GetInt(el, "Plays", 0)),
                CreatedUnixMs = createdSec,
                Targets = targets,
                Restrictions = restrictions ?? []
            };
            return true;
        }

        var native = JsonSerializer.Deserialize<StoredContract>(el.GetRawText(), StoreJsonOptions);
        if (native is null || string.IsNullOrWhiteSpace(native.Title) || native.Targets.Count == 0)
        {
            error = "Invalid contract JSON.";
            return false;
        }
        if (string.IsNullOrWhiteSpace(native.Id))
        {
            var seed = $"{native.UserId}|{native.LevelIndex}|{native.CheckpointIndex}|{native.Title}|{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}";
            native.Id = Convert.ToHexString(SHA1.HashData(Encoding.UTF8.GetBytes(seed))).ToLowerInvariant();
        }
        if (native.CreatedUnixMs == 0)
        {
            native.CreatedUnixMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        }
        contract = native;
        return true;
    }

    private static string? GetStr(JsonElement el, string name)
    {
        foreach (var prop in el.EnumerateObject())
        {
            if (string.Equals(prop.Name, name, StringComparison.OrdinalIgnoreCase))
            {
                return prop.Value.ValueKind switch
                {
                    JsonValueKind.String => prop.Value.GetString(),
                    JsonValueKind.Number => prop.Value.GetRawText(),
                    _ => null
                };
            }
        }
        return null;
    }

    private static int GetInt(JsonElement el, string name, int fallback)
    {
        foreach (var prop in el.EnumerateObject())
        {
            if (string.Equals(prop.Name, name, StringComparison.OrdinalIgnoreCase))
            {
                if (prop.Value.ValueKind == JsonValueKind.Number && prop.Value.TryGetInt32(out var iv))
                {
                    return iv;
                }
                if (prop.Value.ValueKind == JsonValueKind.String && int.TryParse(prop.Value.GetString(), out var sv))
                {
                    return sv;
                }
            }
        }
        return fallback;
    }

    public static string GetLevelName(int levelIndex, int checkpointIndex) => (levelIndex, checkpointIndex) switch
    {
        (0, 40) => "Mansion Ground Floor",
        (1, 10) => "Chinatown Square",
        (2, 10) => "Terminus Hotel",
        (2, 20) => "Upper Floors",
        (3, 10) => "The Library",
        (3, 20) => "Shangri-La",
        (3, 30) => "Trainstation",
        (4, 10) => "Courtyard",
        (4, 20) => "The Vixen Club",
        (4, 30) => "Dressing Rooms",
        (4, 40) => "Derelict Building",
        (4, 50) => "Convenience Store",
        (4, 60) => "Loading Area",
        (4, 70) => "Chinese New Year",
        (6, 10) => "Orphanage Halls",
        (8, 10) => "Gun Shop",
        (9, 10) => "Streets of Hope",
        (9, 20) => "Barbershop",
        (11, 10) => "Dead End",
        (11, 20) => "Old Mill",
        (11, 30) => "Descent",
        (11, 40) => "Factory Compound",
        (12, 10) => "Test Facility",
        (12, 20) => "Decontamination",
        (12, 30) => "R&D",
        (13, 10) => "Patriot's Hangar",
        (13, 20) => "The Arena",
        (14, 10) => "Parking",
        (14, 20) => "Reception",
        (14, 30) => "Cornfield",
        (17, 10) => "Courthouse",
        (17, 20) => "Prison",
        (18, 10) => "County Jail",
        (18, 20) => "Outgunned",
        (18, 30) => "Burn",
        (18, 40) => "Hope Fair",
        (22, 10) => "Blackwater Park",
        (22, 20) => "The Penthouse",
        (25, 10) => "Cemetery Entrance",
        (25, 20) => "Burnwood Family Tomb",
        _ => $"Level {levelIndex}/{checkpointIndex}"
    };

    private void LoadAll()
    {
        if (File.Exists(_configPath))
        {
            try
            {
                _config = JsonSerializer.Deserialize<ServerConfig>(File.ReadAllText(_configPath), StoreJsonOptions) ?? new ServerConfig();
            }
            catch
            {
                _config = new ServerConfig();
            }
        }
        else
        {
            SaveAtomic(_configPath, _config);
        }

        if (File.Exists(_usersPath))
        {
            try
            {
                var loaded = JsonSerializer.Deserialize<Dictionary<string, UserProfileRecord>>(File.ReadAllText(_usersPath), StoreJsonOptions);
                if (loaded != null)
                {
                    foreach (var kv in loaded)
                    {
                        _users[kv.Key] = kv.Value;
                    }
                }
            }
            catch
            {
                // Keep empty users if corrupted; backup is avoided here to keep startup clean unless needed.
            }
        }

        if (File.Exists(_scoresPath))
        {
            try
            {
                var loaded = JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, ScoreBoardRecord>>>(File.ReadAllText(_scoresPath), StoreJsonOptions);
                if (loaded != null)
                {
                    foreach (var kv in loaded)
                    {
                        _scores[kv.Key] = new Dictionary<string, ScoreBoardRecord>(kv.Value, StringComparer.OrdinalIgnoreCase);
                    }
                }
            }
            catch
            {
                // Ignore corrupt scores file on load.
            }
        }

        foreach (var file in Directory.GetFiles(_contractsDir, "*.json"))
        {
            try
            {
                var c = JsonSerializer.Deserialize<StoredContract>(File.ReadAllText(file), StoreJsonOptions);
                if (c != null)
                {
                    if (string.IsNullOrWhiteSpace(c.Id))
                    {
                        c.Id = Path.GetFileNameWithoutExtension(file);
                    }
                    _contracts[c.Id] = c;
                }
            }
            catch
            {
                // Skip unreadable contract file.
            }
        }

        AddActivity($"Loaded {_contracts.Count} contract(s) and {_users.Count} profile(s).");
    }

    private UserProfileRecord GetOrCreateUserLocked(string? rawUserId)
    {
        var uid = string.IsNullOrWhiteSpace(rawUserId) ? "default" : rawUserId.Trim();
        if (!_users.TryGetValue(uid, out var user))
        {
            user = new UserProfileRecord
            {
                UserId = uid,
                DisplayName = uid,
                WalletAmount = Math.Clamp(_config.StartMoney, 0, ServerConfig.MaxMoney)
            };
            _users[uid] = user;
            SaveUsersLocked();
        }
        return user;
    }

    private Dictionary<string, ScoreBoardRecord> GetOrCreateScoreBoardLocked(string id)
    {
        if (!_scores.TryGetValue(id, out var board))
        {
            board = new Dictionary<string, ScoreBoardRecord>(StringComparer.OrdinalIgnoreCase);
            _scores[id] = board;
        }
        return board;
    }

    private static void UpsertTokenLocked(UserProfileRecord user, UserTokenDataDto incoming)
    {
        var existing = user.Tokens.FirstOrDefault(t => t.TokenId == incoming.TokenId && t.SubId == incoming.SubId);
        if (existing is null)
        {
            user.Tokens.Add(new UserTokenDataDto
            {
                TokenId = incoming.TokenId,
                SubId = incoming.SubId,
                Level = incoming.Level
            });
        }
        else if (incoming.Level > existing.Level)
        {
            existing.Level = incoming.Level;
        }
    }

    private ContractDto ToContractDtoLocked(StoredContract c, UserProfileRecord viewer)
    {
        viewer.PlayedContracts.TryGetValue(c.Id, out var played);

        string topFriendId = string.IsNullOrWhiteSpace(c.UserName) ? c.UserId : c.UserName;
        int topScore = c.CreatorScore;
        if (_scores.TryGetValue(c.Id, out var board) && board.Count > 0)
        {
            var best = board.Values.OrderByDescending(x => x.Score).First();
            topFriendId = string.Equals(best.UserId, viewer.UserId, StringComparison.OrdinalIgnoreCase)
                ? viewer.UserId
                : (string.IsNullOrWhiteSpace(c.UserName) ? best.UserId : c.UserName);
            topScore = best.Score;
        }

        return new ContractDto
        {
            Id = c.Id,
            DisplayId = c.Title,
            LevelIndex = c.LevelIndex,
            CheckpointIndex = c.CheckpointIndex,
            Difficulty = c.Difficulty,
            ExitId = c.ExitId,
            UserId = c.UserId,
            UserName = string.IsNullOrWhiteSpace(c.UserName) ? c.UserId : c.UserName,
            Likes = c.Likes,
            Dislikes = c.Dislikes,
            Plays = played?.Plays ?? c.Plays,
            UserScore = played?.BestScore ?? 0,
            Title = c.Title,
            Description = c.Description,
            CompetitionLeader = null,
            CompetitionHighestScore = 0,
            HighestScoringFriendName = topFriendId,
            HighestScoringFriendScore = topScore,
            StartingWeaponToken = c.StartingWeaponToken,
            StartingOutfitToken = c.StartingOutfitToken,
            Targets = new TargetsWrapper { Targets = c.Targets },
            Restrictions = new RestrictionsWrapper { Restrictions = c.Restrictions },
            Competition = null
        };
    }

    private void SaveUsersLocked() => SaveAtomic(_usersPath, _users);
    private void SaveScoresLocked() => SaveAtomic(_scoresPath, _scores);

    private void AddActivity(string message)
    {
        _activity.Add(new ActivityEntry
        {
            Timestamp = DateTime.Now.ToString("HH:mm:ss"),
            Message = message
        });
        if (_activity.Count > 120)
        {
            _activity.RemoveAt(0);
        }
    }

    private static void SaveAtomic<T>(string path, T payload)
    {
        var tmp = path + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(payload, StoreJsonOptions), Encoding.UTF8);
        File.Move(tmp, path, overwrite: true);
    }
}
