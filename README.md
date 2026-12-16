# Hitman: Absolution — Local Contracts Server & Hook

Self-contained local **Contracts Mode** server emulator and x86 `dinput8.dll` proxy hook for Steam **Hitman: Absolution** (`HMA.exe` build `1.0.447.0`).

## Architecture

1. **Client Proxy Hook (`src/Hook/` -> `dinput8.dll` + `hook.ini`)**
   - Built as a 32-bit x86 C++20 DLL with static `/MT` CRT (imports only `KERNEL32.dll`; forwards `DirectInput8Create` lazily to `System32\dinput8.dll`).
   - Validates the host executable (`HMA.exe`) and locates unique AOB signatures inside `.text` before installing inline trampolines:
     - `ZWebServiceClientManager::Create` (`RVA 0x007E22CF` on build `1.0.447.0`): redirects `https://hm5.os.eidos.com/hm5` to `http://127.0.0.1:40147/hm5`.
     - `GetApplicationOptionBool` (`RVA 0x00212930` on build `1.0.447.0`): skips the pre-game splash/launcher window (`EnableSplashScreen=false`) when `skiplauncher=true`.
   - Leaves all original game files untouched; uninstalling only removes `dinput8.dll`, `hook.ini`, and `hook.log`.

2. **Local Contracts Server (`src/Server/` -> `HMA.ContractsServer.exe`)**
   - ASP.NET Core 8.0 (`net8.0`, zero external NuGet dependencies) implementing the OSuite `/hm5` endpoints:
     - Connection & EDM metadata: `os_getStatus`, `$os_metadata`
     - Contracts: `UploadContract`, `SearchForContracts2`, `GetFeaturedContract`, `MarkContractAsPlayed`, `QueueAddContract`, `QueueRemoveContract`, `UpdateContractLikeDislikes`
     - Economy & Unlocks: `GetUserWallet`, `ExecuteWalletTransaction`, `MergeUserTokens`
     - Leaderboards & Profile: `PutScore`, `GetScores`, `GetAverageScores`, `GetScoreComparison`, `GetDeadliestScores`, `GetPopularScores`, `GetRichestScores`, `GetUserOverviewData`, `UpdateUserInfo`, `UpdateUserProfile*`
   - Built-in Web Dashboard at `http://127.0.0.1:40147/` to toggle **Unlimited Money**, adjust payout mode/multiplier, import/export contract JSONs, sync community contracts, and inspect live requests.

## Verified Target Build

- Executable: `HMA.exe` (Steam AppID `203140`)
- Version: `1.0.447.0` (`Machine=0x14C`, `ImageBase=0x00400000`, `DYNAMIC_BASE=False`)
- SHA256: `4F3800010FF8EB85A16B100E2B27F2DFD28F43A8B2F02AD9D683D2C190D96F46`

## Prerequisites

- Windows 10/11 (x64)
- [.NET 8.0 SDK / ASP.NET Core Runtime](https://dotnet.microsoft.com/) (tested with .NET 8.0 Runtime + .NET 10 SDK)
- Visual Studio 2022/2026 Build Tools (C++ x86 MSVC + CMake) to build `dinput8.dll`

## Build & Test

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\build_all.ps1
```

## Install & Play

1. Install `dinput8.dll` and `hook.ini` into your Steam game directory:
   ```powershell
   powershell -ExecutionPolicy Bypass -File .\dist\install_hook.ps1
   ```
   (Pass `-GameDir "D:\Path\To\Hitman Absolution"` if installed in a custom Steam library.)
2. Start the server and launch the game via Steam:
   ```bat
   .\dist\Start-Contracts.bat
   ```
3. To cleanly uninstall the hook without touching any original game file:
   ```powershell
   powershell -ExecutionPolicy Bypass -File .\dist\install_hook.ps1 -Uninstall
   ```

## Credits

- OSuite protocol & metadata documentation informed by [LennardF1989/Hitman-5-Server](https://github.com/LennardF1989/Hitman-5-Server) and [thepeacockproject/Cobra](https://github.com/thepeacockproject/Cobra).
- Community contract sharing hub compatibility compatible with [dadmehr47/Hitman-Absolution-Contracts-Launcher](https://github.com/dadmehr47/Hitman-Absolution-Contracts-Launcher).
