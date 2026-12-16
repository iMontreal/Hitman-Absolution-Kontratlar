#pragma once

#include <cstddef>
#include <cstdint>
#include <vector>

namespace hma::hook {

/// RAII x86 inline detour with prologue trampoline and rollback on failure/unload.
class InlineHook {
public:
    InlineHook() = default;
    ~InlineHook();

    InlineHook(const InlineHook&) = delete;
    InlineHook& operator=(const InlineHook&) = delete;
    InlineHook(InlineHook&& other) noexcept;
    InlineHook& operator=(InlineHook&& other) noexcept;

    /// Installs a 5-byte relative JMP detour at `target`, copying `prologueLen` self-contained instruction bytes.
    bool install(void* target, void* detour, size_t prologueLen, void** outOriginal);

    /// Restores the original prologue bytes and frees the trampoline.
    void uninstall();

    bool isActive() const { return active_; }

private:
    uint8_t* target_ = nullptr;
    uint8_t* trampoline_ = nullptr;
    std::vector<uint8_t> originalBytes_;
    bool active_ = false;
};

} // namespace hma::hook
