#include "aob_scanner.hpp"

#include <cctype>
#include <cstring>

namespace hma::hook {

namespace {

int hexValue(char ch) {
    if (ch >= '0' && ch <= '9') return ch - '0';
    if (ch >= 'a' && ch <= 'f') return ch - 'a' + 10;
    if (ch >= 'A' && ch <= 'F') return ch - 'A' + 10;
    return -1;
}

uint16_t readU16(const uint8_t* p) {
    uint16_t v = 0;
    std::memcpy(&v, p, sizeof(v));
    return v;
}

uint32_t readU32(const uint8_t* p) {
    uint32_t v = 0;
    std::memcpy(&v, p, sizeof(v));
    return v;
}

} // namespace

std::optional<AobPattern> parseAobPattern(std::string_view patternText) {
    AobPattern out;
    size_t i = 0;
    while (i < patternText.size()) {
        while (i < patternText.size() && std::isspace(static_cast<unsigned char>(patternText[i]))) {
            ++i;
        }
        if (i >= patternText.size()) {
            break;
        }
        size_t end = i;
        while (end < patternText.size() && !std::isspace(static_cast<unsigned char>(patternText[end]))) {
            ++end;
        }
        const std::string_view tok = patternText.substr(i, end - i);
        i = end;

        if (tok == "?" || tok == "??") {
            out.bytes.push_back(0);
            out.mask.push_back(0);
            continue;
        }
        if (tok.size() != 2) {
            return std::nullopt;
        }
        const int hi = hexValue(tok[0]);
        const int lo = hexValue(tok[1]);
        if (hi < 0 || lo < 0) {
            return std::nullopt;
        }
        out.bytes.push_back(static_cast<uint8_t>((hi << 4) | lo));
        out.mask.push_back(1);
    }

    if (out.bytes.empty()) {
        return std::nullopt;
    }
    return out;
}

std::vector<size_t> scanAobBuffer(const uint8_t* buffer, size_t bufferSize, const AobPattern& pattern) {
    std::vector<size_t> matches;
    if (!buffer || pattern.bytes.empty() || pattern.bytes.size() != pattern.mask.size()) {
        return matches;
    }
    if (bufferSize < pattern.bytes.size()) {
        return matches;
    }

    const size_t patLen = pattern.bytes.size();
    const size_t limit = bufferSize - patLen;
    for (size_t offset = 0; offset <= limit; ++offset) {
        bool ok = true;
        for (size_t j = 0; j < patLen; ++j) {
            if (pattern.mask[j] && buffer[offset + j] != pattern.bytes[j]) {
                ok = false;
                break;
            }
        }
        if (ok) {
            matches.push_back(offset);
        }
    }
    return matches;
}

std::optional<SectionSlice> findPeTextSection(const uint8_t* imageBytes, size_t imageSize) {
    if (!imageBytes || imageSize < 0x100) {
        return std::nullopt;
    }
    if (readU16(imageBytes) != 0x5A4D) { // "MZ"
        return std::nullopt;
    }
    const uint32_t peOffset = readU32(imageBytes + 0x3C);
    if (peOffset > imageSize || imageSize - peOffset < 24) {
        return std::nullopt;
    }
    if (readU32(imageBytes + peOffset) != 0x00004550) { // "PE\0\0"
        return std::nullopt;
    }

    const uint16_t numSections = readU16(imageBytes + peOffset + 6);
    const uint16_t optHeaderSize = readU16(imageBytes + peOffset + 20);
    const size_t secTableOffset = static_cast<size_t>(peOffset) + 24 + optHeaderSize;
    if (secTableOffset > imageSize || numSections == 0) {
        return std::nullopt;
    }
    if ((imageSize - secTableOffset) / 40 < numSections) {
        return std::nullopt;
    }

    for (uint16_t idx = 0; idx < numSections; ++idx) {
        const uint8_t* sec = imageBytes + secTableOffset + static_cast<size_t>(idx) * 40;
        if (std::memcmp(sec, ".text\0\0\0", 8) == 0) {
            SectionSlice s;
            s.virtualSize = readU32(sec + 8);
            s.virtualAddress = readU32(sec + 12);
            s.rawSize = readU32(sec + 16);
            s.rawOffset = readU32(sec + 20);
            return s;
        }
    }
    return std::nullopt;
}

} // namespace hma::hook
