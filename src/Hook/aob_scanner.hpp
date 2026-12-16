#pragma once

#include <cstddef>
#include <cstdint>
#include <optional>
#include <string_view>
#include <vector>

namespace hma::hook {

struct AobPattern {
    std::vector<uint8_t> bytes;
    std::vector<uint8_t> mask; // 1 = exact byte, 0 = wildcard
};

struct SectionSlice {
    uint32_t virtualAddress = 0;
    uint32_t virtualSize = 0;
    uint32_t rawOffset = 0;
    uint32_t rawSize = 0;
};

/// Parses a space-separated hex AOB pattern such as "55 8B EC ?? 10".
std::optional<AobPattern> parseAobPattern(std::string_view patternText);

/// Scans a contiguous memory buffer and returns all matching byte offsets.
std::vector<size_t> scanAobBuffer(const uint8_t* buffer, size_t bufferSize, const AobPattern& pattern);

/// Finds the ".text" section in a PE32/PE32+ image buffer and validates bounds.
std::optional<SectionSlice> findPeTextSection(const uint8_t* imageBytes, size_t imageSize);

} // namespace hma::hook
