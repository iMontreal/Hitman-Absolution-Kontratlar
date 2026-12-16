#include "aob_scanner.hpp"
#include "ini_config.hpp"
#include "inline_hook.hpp"

#include <cstdint>
#include <cstdlib>
#include <cstring>
#include <filesystem>
#include <fstream>
#include <iostream>
#include <vector>

#define CHECK(expr)                                                                         \
    do {                                                                                    \
        if (!(expr)) {                                                                      \
            std::cerr << "CHECK FAILED (" << __FILE__ << ":" << __LINE__ << "): " #expr "\n"; \
            std::exit(1);                                                                   \
        }                                                                                   \
    } while (0)

namespace {

int __declspec(noinline) __cdecl sampleTarget(int a, int b) {
    volatile int x = a + b;
    volatile int y = x * 2;
    return y + 1;
}

using FnSampleTarget = int(__cdecl*)(int, int);
FnSampleTarget g_origSample = nullptr;

int __cdecl sampleDetour(int a, int b) {
    return g_origSample(a + 10, b);
}

void testIniParser() {
    const std::string ini =
        "\xEF\xBB\xBF"
        "; comment\n"
        "[Options]\n"
        "enabled = true\n"
        "log = 0\n"
        "[HM5]\n"
        "webserviceurl = http://127.0.0.1:40147/hm5\n"
        "skiplauncher = yes\n";

    hma::hook::IniConfig cfg;
    CHECK(cfg.parse(ini));
    CHECK(cfg.getBool("options", "enabled", false) == true);
    CHECK(cfg.getBool("options", "log", true) == false);
    CHECK(cfg.getString("hm5", "webserviceurl") == "http://127.0.0.1:40147/hm5");
    CHECK(cfg.getBool("hm5", "skiplauncher", false) == true);
    CHECK(cfg.getString("hm5", "missing", "fallback") == "fallback");
    std::cout << "[PASS] IniConfig parser tests\n";
}

void testAobScannerSynthetic() {
    const auto pat = hma::hook::parseAobPattern("55 8B EC ?? 10");
    CHECK(pat.has_value());
    CHECK(pat->bytes.size() == 5);
    CHECK(pat->mask[3] == 0);

    const std::vector<uint8_t> buf = {
        0x90, 0x55, 0x8B, 0xEC, 0xAA, 0x10, 0x90, 0x55, 0x8B, 0xEC, 0xBB, 0x10
    };
    const auto hits = hma::hook::scanAobBuffer(buf.data(), buf.size(), *pat);
    CHECK(hits.size() == 2);
    CHECK(hits[0] == 1);
    CHECK(hits[1] == 7);

    CHECK(!hma::hook::parseAobPattern("ZZ 11").has_value());
    CHECK(!hma::hook::parseAobPattern("").has_value());
    std::cout << "[PASS] AOB synthetic pattern tests\n";
}

void testInlineHookRoundTrip() {
    CHECK(sampleTarget(2, 3) == 11);

    const auto* fnBytes = reinterpret_cast<const uint8_t*>(&sampleTarget);
    void* targetPtr = reinterpret_cast<void*>(&sampleTarget);
    if (fnBytes[0] == 0xE9) {
        int32_t rel = 0;
        std::memcpy(&rel, fnBytes + 1, sizeof(rel));
        targetPtr = const_cast<uint8_t*>(fnBytes + 5 + rel);
    }
    const auto* p = static_cast<const uint8_t*>(targetPtr);
    size_t prologueLen = 0;
    if (p[0] == 0x55 && p[1] == 0x8B && p[2] == 0xEC) {
        if ((p[3] == 0x83 && p[4] == 0xEC) || (p[3] == 0x8B && p[4] == 0x45)) {
            prologueLen = 6;
        } else if (p[3] == 0x51 && p[4] == 0x51) {
            prologueLen = 5;
        }
    }
    CHECK(prologueLen >= 5);
    hma::hook::InlineHook hook;
    CHECK(hook.install(targetPtr, reinterpret_cast<void*>(&sampleDetour), prologueLen,
                       reinterpret_cast<void**>(&g_origSample)));
    CHECK(hook.isActive());
    CHECK(sampleTarget(2, 3) == 31);
    hook.uninstall();
    CHECK(!hook.isActive());
    CHECK(sampleTarget(2, 3) == 11);
    std::cout << "[PASS] InlineHook trampoline round-trip test\n";
}

void testAgainstRealHmaExeIfPresent() {
    const std::filesystem::path hmaPath =
        LR"(C:\Program Files (x86)\Steam\steamapps\common\Hitman Absolution\HMA.exe)";
    if (!std::filesystem::exists(hmaPath)) {
        std::cout << "[SKIP] Real HMA.exe not found for read-only AOB test\n";
        return;
    }

    std::ifstream f(hmaPath, std::ios::binary);
    CHECK(f.is_open());
    const std::vector<uint8_t> exeBytes(
        (std::istreambuf_iterator<char>(f)),
        std::istreambuf_iterator<char>());

    const auto text = hma::hook::findPeTextSection(exeBytes.data(), exeBytes.size());
    CHECK(text.has_value());
    CHECK(text->rawOffset + text->rawSize <= exeBytes.size());

    const auto patWeb = hma::hook::parseAobPattern(
        "55 8B EC 81 EC 0C 01 00 00 53 56 57 33 DB 53 8D 45 F0 50 FF 75 08 8D 85");
    const auto patOpt = hma::hook::parseAobPattern(
        "55 8B EC 83 EC 10 E8 35 FD 20 00 8B C8 E8 AE 15 F6 FF 8B 4D 08 8B 10 8B");
    CHECK(patWeb.has_value() && patOpt.has_value());

    const uint8_t* rawText = exeBytes.data() + text->rawOffset;
    const auto webHits = hma::hook::scanAobBuffer(rawText, text->rawSize, *patWeb);
    const auto optHits = hma::hook::scanAobBuffer(rawText, text->rawSize, *patOpt);

    CHECK(webHits.size() == 1);
    CHECK(optHits.size() == 1);

    const uint32_t webRva = text->virtualAddress + static_cast<uint32_t>(webHits[0]);
    const uint32_t optRva = text->virtualAddress + static_cast<uint32_t>(optHits[0]);
    CHECK(webRva == 0x007E22CF);
    CHECK(optRva == 0x00212930);

    std::cout << "[PASS] Real HMA.exe AOB uniqueness verified: WebServiceCreate RVA=0x"
              << std::hex << webRva << ", GetAppOptionBool RVA=0x" << optRva << std::dec << '\n';
}

} // namespace

int main() {
    testIniParser();
    testAobScannerSynthetic();
    testInlineHookRoundTrip();
    testAgainstRealHmaExeIfPresent();
    return 0;
}
