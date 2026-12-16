using System.Text.Json;
using HMA.ContractsServer.Services;
using Microsoft.AspNetCore.Mvc;

namespace HMA.ContractsServer.Controllers;

[ApiController]
public sealed class DashboardController(ContractsStore store) : ControllerBase
{
    private static readonly JsonSerializerOptions PlainJson = new()
    {
        WriteIndented = true
    };

    [HttpGet("/")]
    public ContentResult Index() => Content(DashboardHtml, "text/html; charset=utf-8");

    [HttpGet("/api/state")]
    public IActionResult GetState()
    {
        var cfg = store.GetConfigSnapshot();
        var contracts = store.ListAllContracts().Select(c => new
        {
            c.Id,
            c.Title,
            c.Description,
            Level = ContractsStore.GetLevelName(c.LevelIndex, c.CheckpointIndex),
            c.Difficulty,
            c.UserName,
            c.CreatorScore,
            c.Plays,
            c.Likes,
            Targets = c.Targets.Select(t => t.Name).ToList()
        });
        var users = store.ListUsers().Select(u => new
        {
            u.UserId,
            u.DisplayName,
            Wallet = cfg.UnlimitedMoney ? cfg.UnlimitedAmount : u.WalletAmount,
            u.TotalEarnings,
            u.ContractsCreated,
            UnlockedTokens = u.Tokens.Count
        });
        return new JsonResult(new
        {
            Config = new
            {
                cfg.ListenUrl,
                cfg.UnlimitedMoney,
                RewardMode = cfg.RewardMode.ToString(),
                cfg.RewardMultiplier
            },
            Contracts = contracts,
            Users = users,
            Activity = store.GetActivityLog().TakeLast(40).Reverse()
        }, PlainJson);
    }

    public sealed class ConfigPatchRequest
    {
        public bool? UnlimitedMoney { get; set; }
        public string? RewardMode { get; set; }
        public double? RewardMultiplier { get; set; }
    }

    [HttpPost("/api/config")]
    public IActionResult UpdateConfig([FromBody] ConfigPatchRequest req)
    {
        RewardMode? mode = null;
        if (!string.IsNullOrWhiteSpace(req.RewardMode) && Enum.TryParse<RewardMode>(req.RewardMode, true, out var parsed))
        {
            mode = parsed;
        }
        var updated = store.UpdateConfig(req.UnlimitedMoney, mode, req.RewardMultiplier);
        return new JsonResult(updated, PlainJson);
    }

    [HttpGet("/api/contracts/{id}/export")]
    public IActionResult ExportContract(string id)
    {
        var c = store.GetStoredContract(id);
        if (c is null)
        {
            return NotFound();
        }
        return File(JsonSerializer.SerializeToUtf8Bytes(c, PlainJson), "application/json", $"{c.Id}.json");
    }

    [HttpDelete("/api/contracts/{id}")]
    public IActionResult DeleteContract(string id)
        => store.DeleteContract(id) ? Ok() : NotFound();

    public sealed class ImportRequest
    {
        public string Json { get; set; } = string.Empty;
    }

    [HttpPost("/api/contracts/import")]
    public IActionResult ImportContract([FromBody] ImportRequest req)
    {
        if (store.ImportContract(req.Json, out var msg))
        {
            return new JsonResult(new { ok = true, message = msg }, PlainJson);
        }
        return BadRequest(new { ok = false, message = msg });
    }

    [HttpPost("/api/hub/sync")]
    public async Task<IActionResult> SyncHub()
    {
        var hubUrl = store.GetConfigSnapshot().CommunityHubUrl?.TrimEnd('/');
        if (string.IsNullOrWhiteSpace(hubUrl))
        {
            return BadRequest(new { ok = false, message = "CommunityHubUrl is empty." });
        }

        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(25) };
            http.DefaultRequestHeaders.UserAgent.ParseAdd("HMA-ContractsServer/1.0");
            var json = await http.GetStringAsync($"{hubUrl}/contracts?since=0");
            using var doc = JsonDocument.Parse(json);
            if (!doc.RootElement.TryGetProperty("contracts", out var contractsProp))
            {
                return BadRequest(new { ok = false, message = "Hub response missing contracts array." });
            }

            var added = store.ImportHubContractsArray(contractsProp, maxCount: 0, skipGenericTitle: false);
            return new JsonResult(new { ok = true, added, total = store.ListAllContracts().Count }, PlainJson);
        }
        catch (Exception ex)
        {
            return StatusCode(502, new { ok = false, message = $"Hub fetch failed: {ex.Message}" });
        }
    }

    private const string DashboardHtml = """
<!doctype html>
<html lang="en">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width,initial-scale=1">
<title>Hitman: Absolution — Local Contracts Server</title>
<style>
  :root { --bg:#11090a; --card:#1b1113; --border:#3a1d22; --red:#d62828; --text:#f3ecec; --muted:#a9999b; }
  * { box-sizing:border-box; }
  body { margin:0; font-family:Segoe UI,system-ui,sans-serif; background:radial-gradient(circle at top right,#2b0d11,var(--bg)); color:var(--text); }
  .wrap { max-width:1100px; margin:0 auto; padding:24px; }
  h1 { margin:0 0 6px; font-size:24px; letter-spacing:.5px; }
  .sub { color:var(--muted); margin-bottom:20px; font-size:14px; }
  .grid { display:grid; grid-template-columns:repeat(auto-fit,minmax(300px,1fr)); gap:16px; margin-bottom:18px; }
  .card { background:var(--card); border:1px solid var(--border); border-radius:10px; padding:16px; }
  .card h2 { margin:0 0 12px; font-size:15px; text-transform:uppercase; color:#f4b3b3; letter-spacing:.7px; }
  .row { display:flex; align-items:center; justify-content:space-between; gap:12px; margin:10px 0; }
  .btn { background:var(--red); color:#fff; border:none; border-radius:6px; padding:7px 12px; cursor:pointer; font-weight:600; font-size:13px; }
  .btn.sec { background:#2d2023; border:1px solid var(--border); }
  .btn.sm { padding:4px 8px; font-size:12px; }
  table { width:100%; border-collapse:collapse; font-size:13px; }
  th, td { text-align:left; padding:8px; border-bottom:1px solid var(--border); }
  th { color:#f4b3b3; font-weight:600; }
  textarea, select, input[type=number] { background:#100809; color:var(--text); border:1px solid var(--border); border-radius:6px; padding:6px 8px; }
  textarea { width:100%; min-height:84px; font-family:Consolas,monospace; font-size:12px; }
  .log { max-height:220px; overflow:auto; font-family:Consolas,monospace; font-size:12px; color:#d8c8ca; line-height:1.45; }
  .pill { display:inline-block; padding:2px 8px; border-radius:999px; background:#2b1518; border:1px solid var(--border); font-size:12px; }
</style>
</head>
<body>
<div class="wrap">
  <h1>HITMAN: ABSOLUTION — CONTRACTS SERVER</h1>
  <div class="sub">Local OSuite Emulator &bull; Endpoint: <code>/hm5</code></div>

  <div class="grid">
    <div class="card">
      <h2>Settings</h2>
      <div class="row">
        <span>Unlimited Money</span>
        <input id="unlimited" type="checkbox">
      </div>
      <div class="row">
        <span>Payout Mode</span>
        <select id="rewardMode">
          <option value="EveryCompletion">Every Completion</option>
          <option value="BestScoreDelta">Only New High Score</option>
        </select>
      </div>
      <div class="row">
        <span>Reward Multiplier</span>
        <input id="mult" type="number" step="0.5" min="0" max="100" style="width:90px">
      </div>
      <button class="btn" onclick="saveCfg()">Save Settings</button>
    </div>

    <div class="card">
      <h2>Players</h2>
      <div id="users">Loading...</div>
    </div>

    <div class="card">
      <h2>Import &amp; Community Hub</h2>
      <textarea id="importBox" placeholder="Paste exported contract JSON here..."></textarea>
      <div class="row" style="margin-top:8px">
        <button class="btn" onclick="importContract()">Import JSON</button>
        <button class="btn sec" onclick="syncHub()">Sync Community Hub</button>
      </div>
      <div id="importMsg" class="sub" style="margin:6px 0 0"></div>
    </div>
  </div>

  <div class="card" style="margin-bottom:18px">
    <h2>Saved Contracts (<span id="cCount">0</span>)</h2>
    <table>
      <thead>
        <tr><th>Title</th><th>Level</th><th>Targets</th><th>Best Score</th><th>Plays</th><th>Actions</th></tr>
      </thead>
      <tbody id="contracts"></tbody>
    </table>
  </div>

  <div class="card">
    <h2>Live Activity</h2>
    <div id="log" class="log"></div>
  </div>
</div>
<script>
let dirty = false;
document.querySelectorAll('#unlimited,#rewardMode,#mult').forEach(el => el.addEventListener('change', () => dirty = true));

async function refresh() {
  const r = await fetch('/api/state');
  const d = await r.json();
  if (!dirty) {
    document.getElementById('unlimited').checked = d.Config.UnlimitedMoney;
    document.getElementById('rewardMode').value = d.Config.RewardMode;
    document.getElementById('mult').value = d.Config.RewardMultiplier;
  }
  const uEl = document.getElementById('users');
  uEl.innerHTML = d.Users.length
    ? d.Users.map(u => `<div class="row"><span><b>${esc(u.DisplayName)}</b> <span class="pill">${u.UnlockedTokens} unlocks</span></span><span>$${u.Wallet.toLocaleString()}</span></div>`).join('')
    : '<span class="sub">Launch the game and enter Contracts mode to register your profile.</span>';

  document.getElementById('cCount').textContent = d.Contracts.length;
  const cEl = document.getElementById('contracts');
  cEl.innerHTML = d.Contracts.length
    ? d.Contracts.map(c => `<tr>
        <td><b>${esc(c.Title)}</b><br><span class="sub">${esc(c.Description || '')}</span></td>
        <td>${esc(c.Level)}</td>
        <td>${esc((c.Targets || []).join(', '))}</td>
        <td>${c.CreatorScore.toLocaleString()}</td>
        <td>${c.Plays}</td>
        <td>
          <a class="btn sec sm" href="/api/contracts/${encodeURIComponent(c.Id)}/export">Export</a>
          <button class="btn sm" onclick="delContract('${encodeURIComponent(c.Id)}')">Delete</button>
        </td>
      </tr>`).join('')
    : '<tr><td colspan="6" class="sub">No saved contracts yet. Create one in-game or import a JSON file.</td></tr>';

  document.getElementById('log').innerHTML = d.Activity.map(a => `<div>[${esc(a.Timestamp)}] ${esc(a.Message)}</div>`).join('');
}

async function saveCfg() {
  await fetch('/api/config', {
    method: 'POST',
    headers: {'Content-Type':'application/json'},
    body: JSON.stringify({
      UnlimitedMoney: document.getElementById('unlimited').checked,
      RewardMode: document.getElementById('rewardMode').value,
      RewardMultiplier: parseFloat(document.getElementById('mult').value || '1')
    })
  });
  dirty = false;
  refresh();
}

async function delContract(id) {
  await fetch('/api/contracts/' + id, { method: 'DELETE' });
  refresh();
}

async function importContract() {
  const txt = document.getElementById('importBox').value;
  const r = await fetch('/api/contracts/import', {
    method: 'POST',
    headers: {'Content-Type':'application/json'},
    body: JSON.stringify({ Json: txt })
  });
  const res = await r.json();
  document.getElementById('importMsg').textContent = res.message || '';
  if (r.ok) {
    document.getElementById('importBox').value = '';
    refresh();
  }
}

async function syncHub() {
  const el = document.getElementById('importMsg');
  el.textContent = 'Syncing from community hub...';
  const r = await fetch('/api/hub/sync', { method: 'POST' });
  const res = await r.json();
  el.textContent = r.ok ? `Added ${res.added} new contract(s). Total: ${res.total}` : (res.message || 'Sync failed.');
  if (r.ok) refresh();
}

function esc(s) {
  return String(s).replace(/[&<>"']/g, m => ({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[m]));
}

refresh();
setInterval(refresh, 2500);
</script>
</body>
</html>
""";
}
