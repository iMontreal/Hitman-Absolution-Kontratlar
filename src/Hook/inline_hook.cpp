#include "inline_hook.hpp"

#ifndef WIN32_LEAN_AND_MEAN
#define WIN32_LEAN_AND_MEAN
#endif
#include <Windows.h>

#include <cstring>

namespace hma::hook {

InlineHook::~InlineHook() {
    uninstall();
}

InlineHook::InlineHook(InlineHook&& other) noexcept
    : target_(other.target_),
      trampoline_(other.trampoline_),
      originalBytes_(std::move(other.originalBytes_)),
      active_(other.active_) {
    other.target_ = nullptr;
    other.trampoline_ = nullptr;
    other.active_ = false;
}

InlineHook& InlineHook::operator=(InlineHook&& other) noexcept {
    if (this != &other) {
        uninstall();
        target_ = other.target_;
        trampoline_ = other.trampoline_;
        originalBytes_ = std::move(other.originalBytes_);
        active_ = other.active_;
        other.target_ = nullptr;
        other.trampoline_ = nullptr;
        other.active_ = false;
    }
    return *this;
}

bool InlineHook::install(void* target, void* detour, size_t prologueLen, void** outOriginal) {
    if (active_ || !target || !detour || !outOriginal || prologueLen < 5 || prologueLen > 32) {
        return false;
    }

    auto* targetBytes = static_cast<uint8_t*>(target);
    auto* detourBytes = static_cast<uint8_t*>(detour);

    originalBytes_.assign(targetBytes, targetBytes + prologueLen);

    auto* tramp = static_cast<uint8_t*>(
        VirtualAlloc(nullptr, prologueLen + 5, MEM_COMMIT | MEM_RESERVE, PAGE_EXECUTE_READWRITE));
    if (!tramp) {
        originalBytes_.clear();
        return false;
    }

    std::memcpy(tramp, originalBytes_.data(), prologueLen);
    tramp[prologueLen] = 0xE9;
    const intptr_t trampBackRel =
        reinterpret_cast<intptr_t>(targetBytes + prologueLen) -
        reinterpret_cast<intptr_t>(tramp + prologueLen + 5);
    const int32_t trampRel32 = static_cast<int32_t>(trampBackRel);
    std::memcpy(tramp + prologueLen + 1, &trampRel32, sizeof(trampRel32));

    DWORD oldProtect = 0;
    if (!VirtualProtect(targetBytes, prologueLen, PAGE_EXECUTE_READWRITE, &oldProtect)) {
        VirtualFree(tramp, 0, MEM_RELEASE);
        originalBytes_.clear();
        return false;
    }

    targetBytes[0] = 0xE9;
    const intptr_t detourRel =
        reinterpret_cast<intptr_t>(detourBytes) -
        reinterpret_cast<intptr_t>(targetBytes + 5);
    const int32_t detourRel32 = static_cast<int32_t>(detourRel);
    std::memcpy(targetBytes + 1, &detourRel32, sizeof(detourRel32));
    for (size_t i = 5; i < prologueLen; ++i) {
        targetBytes[i] = 0x90;
    }

    DWORD dummyProtect = 0;
    VirtualProtect(targetBytes, prologueLen, oldProtect, &dummyProtect);
    FlushInstructionCache(GetCurrentProcess(), targetBytes, prologueLen);
    FlushInstructionCache(GetCurrentProcess(), tramp, prologueLen + 5);

    target_ = targetBytes;
    trampoline_ = tramp;
    active_ = true;
    *outOriginal = trampoline_;
    return true;
}

void InlineHook::uninstall() {
    if (!active_) {
        return;
    }
    if (target_ && !originalBytes_.empty()) {
        DWORD oldProtect = 0;
        if (VirtualProtect(target_, originalBytes_.size(), PAGE_EXECUTE_READWRITE, &oldProtect)) {
            std::memcpy(target_, originalBytes_.data(), originalBytes_.size());
            DWORD dummyProtect = 0;
            VirtualProtect(target_, originalBytes_.size(), oldProtect, &dummyProtect);
            FlushInstructionCache(GetCurrentProcess(), target_, originalBytes_.size());
        }
    }
    if (trampoline_) {
        VirtualFree(trampoline_, 0, MEM_RELEASE);
    }
    target_ = nullptr;
    trampoline_ = nullptr;
    originalBytes_.clear();
    active_ = false;
}

} // namespace hma::hook
