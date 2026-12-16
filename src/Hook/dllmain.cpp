#ifndef WIN32_LEAN_AND_MEAN
#define WIN32_LEAN_AND_MEAN
#endif
#include <Windows.h>
#include <Unknwn.h>

#include "aob_scanner.hpp"
#include "ini_config.hpp"
#include "inline_hook.hpp"

#include <cstdint>
#include <cstring>
#include <filesystem>
#include <fstream>
#include <iomanip>
#include <mutex>
#include <sstream>
#include <string>

#pragma comment(linker, "/export:DirectInput8Create=_DirectInput8Create@20")

namespace {

// Verified on Steam HMA.exe build 1.0.447.0 (SHA256: 4F3800010FF8EB85A16B100E2B27F2DFD28F43A8B2F02AD9D683D2C190D96F46)
constexpr char kAobWebServiceCreate[] =
    "55 8B EC 81 EC 0C 01 00 00 53 56 57 33 DB 53 8D 45 F0 50 FF 75 08 8D 85";
constexpr size_t kPrologueWebServiceCreate = 9; // push ebp; mov ebp,esp; sub esp,10Ch

constexpr char kAobGetAppOptionBool[] =
    "55 8B EC 83 EC 10 E8 35 FD 20 00 8B C8 E8 AE 15 F6 FF 8B 4D 08 8B 10 8B";
constexpr size_t kPrologueGetAppOptionBool = 6; // push ebp; mov ebp,esp; sub esp,10h

struct ZString {
    uint32_t m_length;
    const char* m_chars;
};

using FnGetApplicationOptionBool = bool(__cdecl*)(ZString* name, bool defaultValue);
using FnZWebServiceClientManagerCreate = void*(__thiscall*)(void* instance, const char* baseUrl, void* callback);
using FnDirectInput8Create = HRESULT(WINAPI*)(HINSTANCE hinst, DWORD dwVersion, REFIID riidltf, LPVOID* ppvOut, LPUNKNOWN punkOuter);

std::mutex g_logMutex;
std::ofstream g_logFile;
bool g_logEnabled = false;

std::string g_webServiceUrl = "http://127.0.0.1:40147/hm5";
bool g_skipLauncher = true;

hma::hook::InlineHook g_hookWebServiceCreate;
hma::hook::InlineHook g_hookGetAppOptionBool;
FnZWebServiceClientManagerCreate g_origWebServiceCreate = nullptr;
FnGetApplicationOptionBool g_origGetAppOptionBool = nullptr;

std::once_flag g_proxyLoadOnce;
HMODULE g_sysDinput8 = nullptr;
FnDirectInput8Create g_sysDirectInput8Create = nullptr;

void writeLog(const std::string& msg) {
    if (!g_logEnabled) {
        return;
    }
    std::lock_guard<std::mutex> lock(g_logMutex);
    if (!g_logFile.is_open()) {
        return;
    }
    SYSTEMTIME st{};
    GetLocalTime(&st);
    g_logFile << '['
              << std::setfill('0') << std::setw(4) << st.wYear << '-'
              << std::setw(2) << st.wMonth << '-'
              << std::setw(2) << st.wDay << ' '
              << std::setw(2) << st.wHour << ':'
              << std::setw(2) << st.wMinute << ':'
              << std::setw(2) << st.wSecond << "] "
              << msg << '\n';
    g_logFile.flush();
}

std::filesystem::path getModuleDir(HMODULE mod) {
    wchar_t pathBuf[MAX_PATH]{};
    const DWORD len = GetModuleFileNameW(mod, pathBuf, MAX_PATH);
    if (len == 0 || len >= MAX_PATH) {
        return {};
    }
    return std::filesystem::path(pathBuf).parent_path();
}

bool isTargetGameProcess() {
    wchar_t exeBuf[MAX_PATH]{};
    const DWORD len = GetModuleFileNameW(nullptr, exeBuf, MAX_PATH);
    if (len == 0 || len >= MAX_PATH) {
        return false;
    }
    std::filesystem::path exePath(exeBuf);
    std::string filename = hma::hook::toLowerAscii(exePath.filename().string());
    return filename == "hma.exe";
}

bool __cdecl detourGetApplicationOptionBool(ZString* name, bool defaultValue) {
    if (g_skipLauncher && name != nullptr && name->m_chars != nullptr) {
        if (std::strcmp(name->m_chars, "EnableSplashScreen") == 0) {
            writeLog("Skipped launcher splash screen (EnableSplashScreen -> false).");
            return false;
        }
    }
    return g_origGetAppOptionBool(name, defaultValue);
}

void* __fastcall detourZWebServiceClientManagerCreate(void* instance, void* /*edx*/, const char* baseUrl, void* callback) {
    std::ostringstream oss;
    oss << "ZWebServiceClientManager::Create intercepted: original='"
        << (baseUrl ? baseUrl : "<null>")
        << "' -> redirected='" << g_webServiceUrl << "'";
    writeLog(oss.str());
    return g_origWebServiceCreate(instance, g_webServiceUrl.c_str(), callback);
}

void ensureSystemDinput8Loaded() {
    std::call_once(g_proxyLoadOnce, []() {
        wchar_t sysDir[MAX_PATH]{};
        const UINT len = GetSystemDirectoryW(sysDir, MAX_PATH);
        if (len == 0 || len >= MAX_PATH) {
            return;
        }
        std::filesystem::path realDll = std::filesystem::path(sysDir) / L"dinput8.dll";
        g_sysDinput8 = LoadLibraryW(realDll.c_str());
        if (g_sysDinput8) {
            g_sysDirectInput8Create = reinterpret_cast<FnDirectInput8Create>(
                GetProcAddress(g_sysDinput8, "DirectInput8Create"));
        }
        writeLog(g_sysDirectInput8Create
                     ? "Loaded system dinput8.dll proxy."
                     : "ERROR: Failed to resolve system dinput8.dll!");
    });
}

void cleanupAll(bool processTerminating) {
    if (!processTerminating) {
        g_hookGetAppOptionBool.uninstall();
        g_hookWebServiceCreate.uninstall();
    }
    std::lock_guard<std::mutex> lock(g_logMutex);
    if (g_logFile.is_open()) {
        g_logFile.close();
    }
}

void initializePlugin(HMODULE selfModule) {
    if (!isTargetGameProcess()) {
        return;
    }

    const std::filesystem::path baseDir = getModuleDir(selfModule);
    if (baseDir.empty()) {
        return;
    }

    hma::hook::IniConfig cfg;
    const std::filesystem::path iniPath = baseDir / L"hook.ini";
    std::ifstream iniStream(iniPath, std::ios::binary);
    if (!iniStream.is_open()) {
        return;
    }
    const std::string iniText((std::istreambuf_iterator<char>(iniStream)), std::istreambuf_iterator<char>());
    cfg.parse(iniText);

    if (!cfg.getBool("options", "enabled", false)) {
        return;
    }

    g_logEnabled = cfg.getBool("options", "log", false);
    if (g_logEnabled) {
        std::lock_guard<std::mutex> lock(g_logMutex);
        g_logFile.open(baseDir / L"hook.log", std::ios::out | std::ios::trunc);
    }

    g_webServiceUrl = cfg.getString("hm5", "webserviceurl", "http://127.0.0.1:40147/hm5");
    g_skipLauncher = cfg.getBool("hm5", "skiplauncher", true);

    writeLog("HMA.Hook initialized for HMA.exe.");
    if (g_webServiceUrl.empty()) {
        writeLog("ERROR: hm5.webserviceurl is empty; aborting hooks.");
        return;
    }

    const HMODULE exeModule = GetModuleHandleW(nullptr);
    if (!exeModule) {
        writeLog("ERROR: GetModuleHandleW(nullptr) failed.");
        return;
    }

    const auto* dos = reinterpret_cast<const IMAGE_DOS_HEADER*>(exeModule);
    if (dos->e_magic != IMAGE_DOS_SIGNATURE) {
        writeLog("ERROR: Invalid DOS header on HMA.exe.");
        return;
    }
    const auto* nt = reinterpret_cast<const IMAGE_NT_HEADERS32*>(
        reinterpret_cast<const uint8_t*>(exeModule) + dos->e_lfanew);
    if (nt->Signature != IMAGE_NT_SIGNATURE || nt->FileHeader.Machine != IMAGE_FILE_MACHINE_I386) {
        writeLog("ERROR: Unexpected PE architecture (expected x86 PE32).");
        return;
    }

    const size_t imageSize = nt->OptionalHeader.SizeOfImage;
    const auto* imageBytes = reinterpret_cast<const uint8_t*>(exeModule);
    const auto textSec = hma::hook::findPeTextSection(imageBytes, imageSize);
    if (!textSec.has_value() ||
        textSec->virtualAddress >= imageSize ||
        textSec->virtualSize > imageSize - textSec->virtualAddress) {
        writeLog("ERROR: Failed to locate valid .text section in HMA.exe.");
        return;
    }

    const uint8_t* textBase = imageBytes + textSec->virtualAddress;
    const size_t textSize = textSec->virtualSize;

    const auto patWeb = hma::hook::parseAobPattern(kAobWebServiceCreate);
    if (!patWeb.has_value()) {
        return;
    }
    const auto webHits = hma::hook::scanAobBuffer(textBase, textSize, *patWeb);
    if (webHits.size() != 1) {
        std::ostringstream oss;
        oss << "ERROR: ZWebServiceClientManager::Create AOB hit count=" << webHits.size()
            << " (expected 1). Build may differ; hook aborted.";
        writeLog(oss.str());
        return;
    }

    void* webTarget = const_cast<uint8_t*>(textBase + webHits[0]);
    if (!g_hookWebServiceCreate.install(
            webTarget,
            reinterpret_cast<void*>(&detourZWebServiceClientManagerCreate),
            kPrologueWebServiceCreate,
            reinterpret_cast<void**>(&g_origWebServiceCreate))) {
        writeLog("ERROR: Failed to install ZWebServiceClientManager::Create hook.");
        return;
    }
    {
        std::ostringstream oss;
        oss << "Hooked ZWebServiceClientManager::Create at 0x"
            << std::hex << std::uppercase << reinterpret_cast<uintptr_t>(webTarget)
            << " -> target URL: " << g_webServiceUrl;
        writeLog(oss.str());
    }

    if (g_skipLauncher) {
        const auto patOpt = hma::hook::parseAobPattern(kAobGetAppOptionBool);
        if (patOpt.has_value()) {
            const auto optHits = hma::hook::scanAobBuffer(textBase, textSize, *patOpt);
            if (optHits.size() == 1) {
                void* optTarget = const_cast<uint8_t*>(textBase + optHits[0]);
                if (g_hookGetAppOptionBool.install(
                        optTarget,
                        reinterpret_cast<void*>(&detourGetApplicationOptionBool),
                        kPrologueGetAppOptionBool,
                        reinterpret_cast<void**>(&g_origGetAppOptionBool))) {
                    std::ostringstream oss;
                    oss << "Hooked GetApplicationOptionBool at 0x"
                        << std::hex << std::uppercase << reinterpret_cast<uintptr_t>(optTarget);
                    writeLog(oss.str());
                } else {
                    writeLog("WARNING: Failed to install GetApplicationOptionBool hook.");
                }
            } else {
                writeLog("WARNING: GetApplicationOptionBool AOB not unique; launcher skip disabled.");
            }
        }
    }
}

} // namespace

extern "C" HRESULT WINAPI DirectInput8Create(
    HINSTANCE hinst,
    DWORD dwVersion,
    REFIID riidltf,
    LPVOID* ppvOut,
    LPUNKNOWN punkOuter) {
    ensureSystemDinput8Loaded();
    if (!g_sysDirectInput8Create) {
        return E_FAIL;
    }
    return g_sysDirectInput8Create(hinst, dwVersion, riidltf, ppvOut, punkOuter);
}

BOOL APIENTRY DllMain(HMODULE hModule, DWORD reason, LPVOID lpReserved) {
    if (reason == DLL_PROCESS_ATTACH) {
        DisableThreadLibraryCalls(hModule);
        initializePlugin(hModule);
    } else if (reason == DLL_PROCESS_DETACH) {
        cleanupAll(lpReserved != nullptr);
    }
    return TRUE;
}
